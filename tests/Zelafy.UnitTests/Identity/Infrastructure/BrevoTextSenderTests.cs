using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class BrevoTextSenderTests
{
    private const string ApiKey = "xkeysib-chave-ficticia-0123456789";
    private const string Text = "Zelafy: seu cadastro de profissional foi aprovado. Abra o Zelafy para ver.";

    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;
    private readonly LogSink _sink = new();
    private readonly FakeBrevo _brevo = new();

    private BrevoTextSender Sender()
    {
        var brevo = new BrevoSmsOptions { ApiKey = ApiKey, Timeout = TimeSpan.FromSeconds(5) };
        var options = Options.Create(new OtpInfrastructureOptions { HashKey = TestKeys.OtpHashKey, Sender = "Brevo", Brevo = brevo });
        return new BrevoTextSender(new StubHttpClientFactory(_brevo), options, new RecordingLogger<BrevoTextSender>(_sink));
    }

    [Fact]
    public async Task TheNotice_GoesThroughTheSameApiAsTheLoginCode_WithTheTextAsGiven()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":1234567890123}""");

        var result = await Sender().Send(Phone, Text, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var call = _brevo.Calls.Should().ContainSingle().Subject;
        call.Method.Should().Be(HttpMethod.Post);
        call.Uri.Should().Be(new Uri("https://api.brevo.com/v3/transactionalSMS/send"));
        call.Headers["api-key"].Should().Be(ApiKey);

        using var body = JsonDocument.Parse(call.Body);
        body.RootElement.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["sender", "recipient", "content", "type"], "nenhum campo a mais vai ao provedor");
        body.RootElement.GetProperty("sender").GetString().Should().Be("Zelafy");
        body.RootElement.GetProperty("recipient").GetString().Should().Be("5547991234567");
        body.RootElement.GetProperty("type").GetString().Should().Be("transactional");
        body.RootElement.GetProperty("content").GetString().Should().Be(Text);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task AnyNonSuccessStatus_FailsWithTheNoticeError_AndTriesOnlyOnce(HttpStatusCode status)
    {
        _brevo.Answer(status, """{"code":"not_enough_credits","message":"Not enough credits"}""");

        var result = await Sender().Send(Phone, Text, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.TextSendFailed, "não é o erro do código de login: quem avisa decide o que fazer");
        _brevo.Calls.Should().ContainSingle("quem quer repetir decide por conta própria, com limite");
    }

    [Fact]
    public async Task ANetworkFailure_FailsWithTheNoticeError()
    {
        _brevo.Fail(new HttpRequestException(HttpRequestError.ConnectionError));

        var result = await Sender().Send(Phone, Text, CancellationToken.None);

        result.Error.Should().Be(IdentityErrors.TextSendFailed);
    }

    [Fact]
    public async Task TheCancellationOfTheCaller_IsRethrown_NotTurnedIntoAFailure()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => Sender().Send(Phone, Text, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task TheLog_SaysItWasANotice_AndNeverCarriesTheTextThePhoneOrTheKey()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":99}""");
        await Sender().Send(Phone, Text, CancellationToken.None);
        _brevo.Answer(HttpStatusCode.BadRequest, $$"""{"code":"eco","message":"{{ApiKey}} {{Phone.E164}} {{Text}}"}""");
        await Sender().Send(Phone, Text, CancellationToken.None);

        _sink.Entries.Select(entry => entry.EventId).Should().Equal(4003, 4004);
        _sink.Entries.Should().OnlyContain(entry => (string)entry.Properties["Kind"]! == "aviso");
        var everything = string.Join('\n', _sink.Entries.Select(entry =>
            entry.Message + " " + string.Join(' ', entry.Properties.Select(pair => $"{pair.Key}={pair.Value}"))));
        everything.Should().NotContain(ApiKey).And.NotContain(Phone.E164).And.NotContain("991234567").And.NotContain("cadastro de profissional");
    }

    [Fact]
    public async Task ANullArgument_IsRefused()
    {
        var withoutPhone = () => Sender().Send(null!, Text, CancellationToken.None);
        var withoutText = () => Sender().Send(Phone, null!, CancellationToken.None);

        await withoutPhone.Should().ThrowAsync<ArgumentNullException>();
        await withoutText.Should().ThrowAsync<ArgumentNullException>();
        _brevo.Calls.Should().BeEmpty();
    }
}

public class TextSendersTests
{
    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;
    private readonly LogSink _sink = new();

    [Fact]
    public async Task TheLoggingSender_SucceedsAndWritesTheTextWithTheMaskedPhone()
    {
        var sender = new LoggingTextSender(new RecordingLogger<LoggingTextSender>(_sink));

        var result = await sender.Send(Phone, "Zelafy: aviso de teste.", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4006);
        entry.Level.Should().Be(LogLevel.Warning, "só o remetente de desenvolvimento escreve o texto: não pode passar despercebido");
        entry.Message.Should().Contain("Zelafy: aviso de teste.").And.Contain(Phone.Masked);
        entry.Message.Should().NotContain(Phone.E164).And.NotContain("99123-4567");
    }

    [Fact]
    public async Task TheUnavailableSender_FailsClosed_AndLogsAnErrorWithoutThePhoneOrTheText()
    {
        var sender = new UnavailableTextSender(new RecordingLogger<UnavailableTextSender>(_sink));

        var result = await sender.Send(Phone, "Zelafy: aviso de teste.", CancellationToken.None);

        result.IsFailure.Should().BeTrue("nunca fingir que o aviso foi enviado");
        result.Error.Should().Be(IdentityErrors.TextSendFailed);
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4007);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Message.Should().NotContain("aviso de teste").And.NotContain(Phone.E164);
    }

    [Fact]
    public async Task TheLoggingSender_RefusesNullArguments()
    {
        var sender = new LoggingTextSender(new RecordingLogger<LoggingTextSender>(_sink));

        var withoutPhone = () => sender.Send(null!, "texto", CancellationToken.None);
        var withoutText = () => sender.Send(Phone, null!, CancellationToken.None);

        await withoutPhone.Should().ThrowAsync<ArgumentNullException>();
        await withoutText.Should().ThrowAsync<ArgumentNullException>();
    }
}
