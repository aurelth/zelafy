using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// O Brevo de mentira da API de teste: guarda cada pedido que o remetente faz e responde o que o teste mandar. Fica no
/// lugar do manipulador primário do cliente HTTP, então o resto (registro, opções, cabeçalhos, JSON) é o de verdade.
/// </summary>
internal sealed partial class BrevoStub : HttpMessageHandler
{
    private readonly ConcurrentQueue<StubbedRequest> _requests = new();

    public HttpStatusCode Status { get; set; } = HttpStatusCode.Created;

    public string ResponseBody { get; set; } = """{"messageId":4242}""";

    public IReadOnlyList<StubbedRequest> Requests => [.. _requests];

    /// <summary>O código de 6 dígitos do último SMS enviado ao celular (o texto do SMS é o que o Brevo entregaria).</summary>
    public string LastCodeSentTo(string e164)
    {
        var recipient = e164[1..];
        var request = _requests.Last(candidate => candidate.Recipient == recipient);
        return SixDigits().Match(request.Content).Value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        using var json = JsonDocument.Parse(body);
        _requests.Enqueue(new StubbedRequest(
            request.RequestUri!,
            request.Headers.TryGetValues("api-key", out var keys) ? keys.Single() : null,
            json.RootElement.GetProperty("sender").GetString()!,
            json.RootElement.GetProperty("recipient").GetString()!,
            json.RootElement.GetProperty("content").GetString()!));

        return new HttpResponseMessage(Status) { Content = new StringContent(ResponseBody, Encoding.UTF8, "application/json") };
    }

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex SixDigits();
}

internal sealed record StubbedRequest(Uri Uri, string? ApiKey, string Sender, string Recipient, string Content);

internal sealed class BrevoApiFactory(
    string connectionString,
    BrevoStub brevo,
    IReadOnlyDictionary<string, string?>? settings = null) : ApiFactory
{
    public const string ApiKey = "xkeysib-chave-ficticia-da-api-de-teste";

    protected override IReadOnlyDictionary<string, string?> ExtraSettings { get; } = settings ?? new Dictionary<string, string?>();

    protected override string PostgresConnectionString => connectionString;

    protected override bool UseFakeAtomicWork => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Postgres:MigrateOnStart", "true");
        builder.UseSetting("Identity:Otp:Sender", "Brevo");
        builder.UseSetting("Identity:Otp:Brevo:ApiKey", ApiKey);
        builder.ConfigureTestServices(services =>
            services.AddHttpClient(BrevoSmsClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => brevo));
    }
}

/// <summary>Um banco novo e a API em cima dele, com o remetente do Brevo ligado ao Brevo de mentira.</summary>
public class BrevoApiFixture : IAsyncLifetime
{
    /// <summary>Configuração que a classe de testes acrescenta; nula deixa valer a de teste padrão.</summary>
    protected virtual IReadOnlyDictionary<string, string?>? Settings => null;

    internal TestDatabase Database { get; private set; } = null!;

    internal BrevoStub Brevo { get; } = new();

    internal BrevoApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.Create();
        Factory = new BrevoApiFactory(Database.ConnectionString, Brevo, Settings);
        _ = Factory.Server;
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}

/// <summary>O login pela API de verdade com o remetente do Brevo escolhido por configuração, sem SMS de verdade.</summary>
public class BrevoSmsTests(BrevoApiFixture fixture) : IClassFixture<BrevoApiFixture>
{
    private BrevoStub Brevo => fixture.Brevo;

    private LoginClient NewClient()
        => new(fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false }));

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task TheCodeSentThroughBrevo_LogsTheUserIn_ThroughTheWholeApi()
    {
        Brevo.Status = HttpStatusCode.Created;
        var phone = TestPhones.New();
        var client = NewClient();

        var requested = await client.RequestCode(phone.Formatted);

        requested.StatusCode.Should().Be(HttpStatusCode.OK);
        var recipient = phone.E164[1..];
        var sms = Brevo.Requests.Should().ContainSingle(request => request.Recipient == recipient).Subject;
        sms.Uri.Should().Be(new Uri("https://api.brevo.com/v3/transactionalSMS/send"));
        sms.ApiKey.Should().Be(BrevoApiFactory.ApiKey);
        sms.Sender.Should().Be("Zelafy");

        var verified = await client.Verify(phone.Formatted, Brevo.LastCodeSentTo(phone.E164));

        verified.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(verified)).GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    public async Task WhenBrevoRefusesTheSms_TheApiAnswers500_WithoutLeakingAnything_AndTheChallengeIsUndone(HttpStatusCode status)
    {
        var phone = TestPhones.New();
        var client = NewClient();
        Brevo.Status = status;
        Brevo.ResponseBody = $$"""{"code":"service_unavailable","message":"{{BrevoApiFactory.ApiKey}}","detalhe":"corpo-secreto-do-brevo"}""";

        var failed = await client.RequestCode(phone.Formatted);
        var body = await failed.Content.ReadAsStringAsync();

        failed.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        using (var problem = JsonDocument.Parse(body))
        {
            problem.RootElement.GetProperty("code").GetString().Should().Be("identity.otp.send_failed");
        }

        body.Should().NotContain("corpo-secreto-do-brevo").And.NotContain(BrevoApiFactory.ApiKey);

        // O desafio foi desfeito junto com o envio: o mesmo celular pede de novo na hora, sem esperar o intervalo de reenvio.
        Brevo.Status = HttpStatusCode.Created;
        Brevo.ResponseBody = """{"messageId":1}""";
        var again = await client.RequestCode(phone.Formatted);

        again.StatusCode.Should().Be(HttpStatusCode.OK, "um envio que falhou não conta como código enviado");
    }

    [Fact]
    public async Task NothingSensitive_EndsUpInTheApiLogs_WhetherTheSmsWorksOrNot()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        Brevo.Status = HttpStatusCode.Created;
        Brevo.ResponseBody = """{"messageId":4242}""";
        await client.RequestCode(phone.Formatted);
        var code = Brevo.LastCodeSentTo(phone.E164);
        var failing = TestPhones.New();
        Brevo.Status = HttpStatusCode.BadRequest;
        Brevo.ResponseBody = """{"code":"invalid_parameter","message":"Sender name is not valid","detalhe":"corpo-secreto-do-brevo"}""";
        await NewClient().RequestCode(failing.Formatted);

        var logs = string.Join('\n', fixture.Factory.Logs.Events.Select(Zelafy.IntegrationTests.LogEventExtensions.Json));

        logs.Should().Contain("4003", "o envio aceito deixa o rastro do status e do messageId")
            .And.Contain("4242")
            .And.Contain("4004")
            .And.Contain("invalid_parameter", "o motivo do Brevo dá o diagnóstico do primeiro envio")
            .And.Contain("Sender name is not valid");
        logs.Should().NotContain(BrevoApiFactory.ApiKey).And.NotContain("corpo-secreto-do-brevo", "só o code e a message do erro são lidos");
        logs.Should().NotContain(phone.E164).And.NotContain(phone.Formatted).And.NotContain(failing.E164);
        logs.Should().NotContain("Zelafy: seu codigo", "o texto do SMS carrega o código");
        Regex.IsMatch(logs, $@"\b{code}\b").Should().BeFalse("o código de login não vai para o log");
    }
}
