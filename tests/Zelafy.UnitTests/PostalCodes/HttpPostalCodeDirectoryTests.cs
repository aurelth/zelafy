using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.PostalCodes;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.UnitTests.Marketplace;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.PostalCodes;

/// <summary>A BrasilAPI e o ViaCEP de mentira: cada um responde o que o teste mandar, e fica o registro do que foi pedido.</summary>
internal sealed class FakePostalServices : HttpMessageHandler, IHttpClientFactory
{
    private readonly Dictionary<string, Func<CancellationToken, Task<HttpResponseMessage>>> _answers = [];

    public List<string> Asked { get; } = [];

    public FakePostalServices BrasilApi(HttpStatusCode status, string body) => Answer("brasilapi.com.br", status, body);

    public FakePostalServices ViaCep(HttpStatusCode status, string body) => Answer("viacep.com.br", status, body);

    public FakePostalServices Fails(string host, Exception exception)
    {
        _answers[host] = _ => Task.FromException<HttpResponseMessage>(exception);
        return this;
    }

    public FakePostalServices NeverAnswers(string host)
    {
        _answers[host] = async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("não chega aqui");
        };
        return this;
    }

    public HttpClient CreateClient(string name)
    {
        name.Should().Be(HttpPostalCodeDirectory.HttpClientName);
        return new HttpClient(this, disposeHandler: false);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked.Add(request.RequestUri!.AbsoluteUri);
        return _answers[request.RequestUri.Host](cancellationToken);
    }

    private FakePostalServices Answer(string host, HttpStatusCode status, string body)
    {
        _answers[host] = _ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        return this;
    }
}

public sealed class HttpPostalCodeDirectoryTests : IDisposable
{
    private const string Cep = "89010100";
    private const string BrasilApiHost = "brasilapi.com.br";
    private const string ViaCepHost = "viacep.com.br";

    private const string FromBrasilApi =
        """{"cep":"89010100","state":"SC","city":"Blumenau","neighborhood":"Centro","street":"Rua de Teste","service":"open-cep"}""";

    private const string FromViaCep =
        """{"cep":"89010-100","logradouro":"Rua da Reserva","complemento":"","bairro":"Centro","localidade":"Blumenau","uf":"SC","ibge":"4202404"}""";

    private const string MissingInViaCep = """{"erro":"true"}""";

    private readonly FakePostalServices _services = new();
    private readonly MovableClock _clock = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly LogSink _logs = new();
    private readonly HttpPostalCodeDirectory _directory;

    public HttpPostalCodeDirectoryTests()
        => _directory = new HttpPostalCodeDirectory(_services, _clock, new RecordingLogger<HttpPostalCodeDirectory>(_logs)) { Patience = TimeSpan.FromMilliseconds(150) };

    public void Dispose()
    {
        _directory.Dispose();
        _services.Dispose();
    }

    private Task<PostalCodeLookup> Find(string cep = Cep) => _directory.Find(cep, _ => true, default);

    [Fact]
    public async Task TheFirstService_IsEnoughWhenItAnswers()
    {
        _services.BrasilApi(HttpStatusCode.OK, FromBrasilApi);

        var found = await Find();

        found.Outcome.Should().Be(PostalCodeOutcome.Found);
        found.Address.Should().Be(new PostalCodeAddress(Cep, "Rua de Teste", "Centro", "Blumenau", "SC", null));
        _services.Asked.Should().Equal("https://brasilapi.com.br/api/cep/v1/89010100");
        _logs.Entries.Should().BeEmpty();
    }

    public static TheoryData<string> WaysTheFirstServiceFails => ["down", "timeout", "404", "500", "html", "empty", "no-city", "array", "huge"];

    [Theory]
    [MemberData(nameof(WaysTheFirstServiceFails))]
    public async Task TheSpare_AnswersWhenTheFirstDoesNot(string way)
    {
        _ = way switch
        {
            "down" => _services.Fails(BrasilApiHost, new HttpRequestException("falha para 89010100")),
            "timeout" => _services.NeverAnswers(BrasilApiHost),
            "404" => _services.BrasilApi(HttpStatusCode.NotFound, """{"name":"CepPromiseError"}"""),
            "500" => _services.BrasilApi(HttpStatusCode.InternalServerError, FromBrasilApi),
            "html" => _services.BrasilApi(HttpStatusCode.OK, "<html></html>"),
            "empty" => _services.BrasilApi(HttpStatusCode.OK, string.Empty),
            "no-city" => _services.BrasilApi(HttpStatusCode.OK, """{"state":"SC","city":" "}"""),
            "array" => _services.BrasilApi(HttpStatusCode.OK, "[]"),
            _ => _services.BrasilApi(HttpStatusCode.OK, $$"""{"state":"SC","city":"Blumenau","x":"{{new string('a', 20_000)}}"}"""),
        };
        _services.ViaCep(HttpStatusCode.OK, FromViaCep);

        var found = await Find();

        found.Address.Should().Be(new PostalCodeAddress(Cep, "Rua da Reserva", "Centro", "Blumenau", "SC", 4202404));
        _services.Asked.Should().HaveCount(2);
        _services.Asked[1].Should().Be("https://viacep.com.br/ws/89010100/json/");
        var warning = _logs.Entries.Should().ContainSingle().Subject;
        warning.EventId.Should().Be(6001);
        warning.Message.Should().Contain("BrasilAPI").And.NotContain(Cep, "o CEP diz onde a pessoa mora");
        warning.Exception.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"erro":"true"}""")]
    [InlineData("""{"erro":true}""")]
    public async Task ThePostalCode_DoesNotExistWhenTheSpareSaysSo(string answer)
    {
        _services.BrasilApi(HttpStatusCode.NotFound, "{}").ViaCep(HttpStatusCode.OK, answer);

        (await Find()).Should().Be(PostalCodeLookup.NotFound);
    }

    [Fact]
    public async Task NobodyAnswering_IsNotTheSameAsNotExisting()
    {
        _services.BrasilApi(HttpStatusCode.NotFound, "{}").Fails(ViaCepHost, new IOException());

        (await Find()).Should().Be(PostalCodeLookup.Unavailable);
    }

    [Fact]
    public async Task AnAddressThatIsNoUse_IsLeftForTheNextService()
    {
        _services.BrasilApi(HttpStatusCode.OK, FromBrasilApi).ViaCep(HttpStatusCode.OK, FromViaCep);

        var found = await _directory.Find(Cep, address => address.IbgeCode is not null, default);

        found.Address!.Street.Should().Be("Rua da Reserva");
        _logs.Entries.Should().ContainSingle().Which.EventId.Should().Be(6002);

        (await _directory.Find("89010101", _ => false, default)).Should().Be(PostalCodeLookup.Unavailable);
    }

    [Fact]
    public async Task TheOnlyPostalCodeOfASmallCity_HasNoStreetNorNeighborhood()
    {
        _services.BrasilApi(HttpStatusCode.OK, """{"state":"sc","city":"Timbó","neighborhood":"","street":null}""");

        (await Find("89120000")).Address.Should().Be(new PostalCodeAddress("89120000", null, null, "Timbó", "SC", null));
    }

    [Fact]
    public async Task TheAnswer_IsKeptForADay_AndTheAbsenceForTenMinutes()
    {
        _services.BrasilApi(HttpStatusCode.OK, FromBrasilApi);
        await Find();
        _clock.Advance(HttpPostalCodeDirectory.FoundLifetime - TimeSpan.FromMinutes(1));
        await Find();
        _services.Asked.Should().HaveCount(1);
        _clock.Advance(TimeSpan.FromMinutes(2));
        await Find();
        _services.Asked.Should().HaveCount(2);

        _services.BrasilApi(HttpStatusCode.NotFound, "{}").ViaCep(HttpStatusCode.OK, MissingInViaCep);
        await Find("99999999");
        _clock.Advance(HttpPostalCodeDirectory.NotFoundLifetime - TimeSpan.FromMinutes(1));
        await Find("99999999");
        _services.Asked.Should().HaveCount(4);
        _clock.Advance(TimeSpan.FromMinutes(2));
        await Find("99999999");
        _services.Asked.Should().HaveCount(6);
    }

    [Fact]
    public async Task AFailure_IsNeverKept()
    {
        _services.Fails(BrasilApiHost, new HttpRequestException()).Fails(ViaCepHost, new HttpRequestException());
        (await Find()).Should().Be(PostalCodeLookup.Unavailable);

        _services.BrasilApi(HttpStatusCode.OK, FromBrasilApi);

        (await Find()).Outcome.Should().Be(PostalCodeOutcome.Found);
    }

    [Fact]
    public async Task WhoGivesUpWaiting_StopsTheSearch()
    {
        using var giveUp = new CancellationTokenSource();
        _services.NeverAnswers(BrasilApiHost).ViaCep(HttpStatusCode.OK, FromViaCep);

        var search = _directory.Find(Cep, _ => true, giveUp.Token);
        await giveUp.CancelAsync();

        await search.Invoking(task => task).Should().ThrowAsync<OperationCanceledException>();
        _services.Asked.Should().HaveCount(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("8901010")]
    [InlineData("89010-10")]
    [InlineData("../../ab")]
    [InlineData("８９０１０１００")]
    public async Task OnlyEightDigits_ReachTheAddressOfAService(string cep)
    {
        await FluentActions.Awaiting(() => Find(cep)).Should().ThrowAsync<ArgumentException>();

        _services.Asked.Should().BeEmpty();
    }

    [Fact]
    public void TheRegistration_IdentifiesTheApp_AndSharesOneDirectory()
    {
        using var provider = new ServiceCollection().AddLogging().AddPostalCodes().AddPostalCodes().BuildServiceProvider();

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(HttpPostalCodeDirectory.HttpClientName);
        client.DefaultRequestHeaders.UserAgent.ToString().Should().Contain("Zelafy");
        provider.GetServices<IPostalCodeDirectory>().Should().ContainSingle().Which.Should().BeSameAs(provider.GetRequiredService<IPostalCodeDirectory>());
    }

    [Fact]
    public async Task AnAddressFromAnotherState_IsNotBelieved_AndTheSpareIsAsked()
    {
        // O que a BrasilAPI respondeu de verdade em 2026-12-28 para um CEP que não existe, da faixa do Rio Grande do Sul.
        _services.BrasilApi(HttpStatusCode.OK, """{"cep":"99999999","state":"PR","city":"Sarandi","neighborhood":"Jardim Centro Cívico","street":"Avenida das Torres"}""")
            .ViaCep(HttpStatusCode.OK, MissingInViaCep);

        (await Find("99999999")).Outcome.Should().Be(PostalCodeOutcome.NotFound);

        _services.Asked.Should().HaveCount(2);
        _logs.Entries.Should().ContainSingle(entry => entry.EventId == 6002);
    }
}

public class PostalCodeRangesTests
{
    [Theory]
    [InlineData("01001000", "SP")]
    [InlineData("19999999", "SP")]
    [InlineData("20000000", "RJ")]
    [InlineData("69300000", "RR")]
    [InlineData("69400000", "AM")]
    [InlineData("72799999", "DF")]
    [InlineData("72800000", "GO")]
    [InlineData("73000000", "DF")]
    [InlineData("73700000", "GO")]
    [InlineData("76800000", "RO")]
    [InlineData("87999999", "PR")]
    [InlineData("88000000", "SC")]
    [InlineData("89999999", "SC")]
    [InlineData("90000000", "RS")]
    public void EachPostalCode_IsOfOneState(string postalCode, string state)
    {
        PostalCodeRanges.CanBeIn(postalCode, state).Should().BeTrue();
        PostalCodeRanges.CanBeIn(postalCode, state == "SC" ? "PR" : "SC").Should().BeFalse();
    }

    [Fact]
    public void APostalCodeOutOfEveryRange_DeniesNobody() => PostalCodeRanges.CanBeIn("78900000", "RO").Should().BeTrue();
}
