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

public class BrevoOtpSenderTests
{
    private const string ApiKey = "xkeysib-chave-ficticia-0123456789";
    private const string Code = "482913";

    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;
    private readonly LogSink _sink = new();
    private readonly FakeBrevo _brevo = new();

    private BrevoOtpSender Sender(Action<BrevoSmsOptions>? configure = null)
    {
        var brevo = new BrevoSmsOptions { ApiKey = ApiKey, Timeout = TimeSpan.FromSeconds(5) };
        configure?.Invoke(brevo);
        var options = Options.Create(new OtpInfrastructureOptions { HashKey = TestKeys.OtpHashKey, Sender = "Brevo", Brevo = brevo });
        return new BrevoOtpSender(new StubHttpClientFactory(_brevo), options, new RecordingLogger<BrevoOtpSender>(_sink));
    }

    /// <summary>Um envio que falhou sempre é o mesmo erro, de texto genérico: o motivo vai só para o log.</summary>
    private static void ShouldBeAFailedSend(Zelafy.SharedKernel.Results.Result result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
    }

    [Fact]
    public async Task TheRequest_HasTheShapeOfBrevosTransactionalSmsApi()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":1234567890123}""");

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var call = _brevo.Calls.Should().ContainSingle().Subject;
        call.Method.Should().Be(HttpMethod.Post);
        call.Uri.Should().Be(new Uri("https://api.brevo.com/v3/transactionalSMS/send"));
        call.Headers["api-key"].Should().Be(ApiKey);
        call.Headers["Accept"].Should().Contain("application/json");
        call.ContentType.Should().Be("application/json");

        using var body = JsonDocument.Parse(call.Body);
        body.RootElement.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["sender", "recipient", "content", "type"], "nenhum campo a mais vai ao provedor");
        body.RootElement.GetProperty("sender").GetString().Should().Be("Zelafy");
        body.RootElement.GetProperty("recipient").GetString().Should().Be("5547991234567", "o código do país, sem o +");
        body.RootElement.GetProperty("type").GetString().Should().Be("transactional");
        body.RootElement.GetProperty("content").GetString().Should().Be("Zelafy: seu codigo e 482913. Nao compartilhe com ninguem.");
    }

    [Fact]
    public async Task TheText_IsAsciiAndFitsOneSmsSegment()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":1}""");

        await Sender().Send(Phone, "123456789012", CancellationToken.None);

        using var body = JsonDocument.Parse(_brevo.Calls.Single().Body);
        var content = body.RootElement.GetProperty("content").GetString()!;
        content.ToCharArray().Should().OnlyContain(character => character < 128, "acento faria o SMS virar Unicode, mais caro e dividido em segmentos menores");
        content.Length.Should().BeLessThanOrEqualTo(160);
    }

    [Fact]
    public async Task TheConfiguredSenderNameAndAKeyWithSurroundingSpaces_AreUsed()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":1}""");

        await Sender(brevo =>
        {
            brevo.SenderName = "ZelafyDev";
            brevo.ApiKey = $"  {ApiKey}\r\n";
        }).Send(Phone, Code, CancellationToken.None);

        var call = _brevo.Calls.Single();
        call.Headers["api-key"].Should().Be(ApiKey, "um segredo colado costuma trazer fim de linha");
        JsonDocument.Parse(call.Body).RootElement.GetProperty("sender").GetString().Should().Be("ZelafyDev");
    }

    [Fact]
    public async Task AnAcceptedSms_IsLoggedAtInformationLevel_WithTheStatusTheDurationAndTheMessageId()
    {
        _brevo.Answer(HttpStatusCode.Created, """{"messageId":1234567890123}""");

        await Sender().Send(Phone, Code, CancellationToken.None);

        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4003);
        entry.Level.Should().Be(LogLevel.Information);
        entry.Message.Should().Contain("201").And.Contain("1234567890123");
        entry.Properties["StatusCode"].Should().Be(201);
        entry.Properties["MessageId"].Should().Be("1234567890123");
        entry.Properties["ElapsedMs"].Should().BeOfType<long>();
    }

    [Theory]
    [InlineData("""{"messageId":"abc-123"}""", "abc-123")]
    [InlineData("""{"messageId":"com espaço"}""", "(não informado)")]
    [InlineData("""{"messageId":"linha\nnova"}""", "(não informado)")]
    [InlineData("""{"messageId":{"a":1}}""", "(não informado)")]
    [InlineData("""{"outro":1}""", "(não informado)")]
    [InlineData("""[1,2]""", "(não informado)")]
    [InlineData("não é json", "(não informado)")]
    [InlineData("", "(não informado)")]
    public async Task TheMessageId_IsLoggedOnlyWhenItLooksLikeAnIdentifier_AndNeverMakesTheSendFail(string body, string expected)
    {
        _brevo.Answer(HttpStatusCode.Created, body);

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        result.IsSuccess.Should().BeTrue("o SMS já foi aceito: o corpo da resposta não decide isso");
        _sink.Entries.Single().Properties["MessageId"].Should().Be(expected);
    }

    [Fact]
    public async Task AHugeSuccessBody_IsNotReadBeyondALimit_AndStillSucceeds()
    {
        _brevo.Answer(HttpStatusCode.Created, new string('x', 200_000));

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _sink.Entries.Single().Properties["MessageId"].Should().Be("(não informado)");
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Accepted)]
    public async Task AnyOtherSuccessStatus_IsAlsoAnAcceptedSms(HttpStatusCode status)
    {
        _brevo.Answer(status, """{"messageId":7}""");

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Found)]
    public async Task AnyNonSuccessStatus_FailsTheSend_WithoutRetrying_AndLogsTheProvidersCodeAndReason(HttpStatusCode status)
    {
        _brevo.Answer(status, """{"code":"invalid_parameter","message":"Sender name is not valid","detalhe":"segredo-do-corpo"}""");

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        ShouldBeAFailedSend(result);
        _brevo.Calls.Should().ContainSingle("repetir gastaria outro crédito e podia entregar dois códigos");
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4004);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["StatusCode"].Should().Be((int)status);
        entry.Properties["BrevoCode"].Should().Be("invalid_parameter");
        entry.Properties["Reason"].Should().Be("Sender name is not valid");
        entry.Message.Should().Contain("invalid_parameter").And.Contain("Sender name is not valid");
        entry.Message.Should().NotContain("segredo-do-corpo", "só o code e a message do erro são lidos: o resto do corpo nunca");
    }

    [Theory]
    [InlineData("""{"code":"not_enough_credits","message":"Not enough credits"}""", "not_enough_credits", "Not enough credits")]
    [InlineData("""{"code":400,"message":"Bad request"}""", "400", "Bad request")]
    [InlineData("""{"code":"com espaço","message":"x"}""", "(não informado)", "x")]
    [InlineData("""{"code":"código-fora-do-ascii","message":"x"}""", "(não informado)", "x")]
    [InlineData("""{"code":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","message":"x"}""", "(não informado)", "x")]
    [InlineData("""{"code":{"a":1},"message":"x"}""", "(não informado)", "x")]
    [InlineData("""{"message":"só a mensagem"}""", "(não informado)", "s? a mensagem")]
    [InlineData("""{"code":"so_o_codigo"}""", "so_o_codigo", "(não informado)")]
    [InlineData("""{"code":"a","message":42}""", "a", "(não informado)")]
    [InlineData("""{"code":"a","message":"   "}""", "a", "(não informado)")]
    [InlineData("""[1,2]""", "(não informado)", "(não informado)")]
    [InlineData("não é json", "(não informado)", "(não informado)")]
    [InlineData("", "(não informado)", "(não informado)")]
    public async Task TheProvidersCodeAndReason_AreLoggedOnlyInTheFormsThatAreSafe_AndNeverChangeTheResult(
        string body,
        string expectedCode,
        string expectedReason)
    {
        _brevo.Answer(HttpStatusCode.BadRequest, body);

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        ShouldBeAFailedSend(result);
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.Properties["BrevoCode"].Should().Be(expectedCode);
        entry.Properties["Reason"].Should().Be(expectedReason);
    }

    [Fact]
    public async Task TheReason_HasEveryDigitReplaced_SoANumberOrACodeNeverReachesTheLog()
    {
        _brevo.Answer(HttpStatusCode.BadRequest, $$"""{"code":"invalid_parameter","message":"Recipient {{Phone.E164}} is invalid, code {{Code}}, 47 99 12 34"}""");

        await Sender().Send(Phone, Code, CancellationToken.None);

        var reason = (string)_sink.Entries.Single().Properties["Reason"]!;
        reason.Should().Be("Recipient +############# is invalid, code ######, ## ## ## ##");
    }

    [Fact]
    public async Task TheReason_HasTheApiKeyErased_EvenWhenItHasNoDigits()
    {
        var key = "chave-sem-numeros-abcdefghij";
        _brevo.Answer(HttpStatusCode.Unauthorized, $$"""{"code":"unauthorized","message":"Key {{key}} is not allowed"}""");

        await Sender(brevo => brevo.ApiKey = $"  {key}  ").Send(Phone, Code, CancellationToken.None);

        _sink.Entries.Single().Properties["Reason"].Should().Be("Key *** is not allowed");
    }

    [Fact]
    public async Task TheReason_IsAsciiWithoutControlCharacters()
    {
        _brevo.Answer(HttpStatusCode.BadRequest, "{\"code\":\"a\",\"message\":\"Número\\ninválido\\t\\u0000fim\"}");

        await Sender().Send(Phone, Code, CancellationToken.None);

        _sink.Entries.Single().Properties["Reason"].Should().Be("N?mero?inv?lido??fim");
    }

    [Fact]
    public async Task ALongReason_IsCutAtOneHundredAndTwentyCharacters()
    {
        _brevo.Answer(HttpStatusCode.BadRequest, $$"""{"code":"a","message":"{{new string('a', 300)}}"}""");

        await Sender().Send(Phone, Code, CancellationToken.None);

        _sink.Entries.Single().Properties["Reason"].Should().Be(new string('a', 120) + "...");
    }

    [Fact]
    public async Task AHugeErrorBody_IsNotReadBeyondALimit_AndStillFailsTheSend()
    {
        _brevo.Answer(HttpStatusCode.BadRequest, new string('x', 200_000));

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        ShouldBeAFailedSend(result);
        _sink.Entries.Single().Properties["BrevoCode"].Should().Be("(não informado)");
    }

    [Fact]
    public async Task AResponseThatNeverComes_FailsTheSendWhenTheTimeoutPasses()
    {
        _brevo.NeverAnswer();

        var result = await Sender(brevo => brevo.Timeout = TimeSpan.FromMilliseconds(80)).Send(Phone, Code, CancellationToken.None);

        ShouldBeAFailedSend(result);
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4005);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["Reason"].Should().Be("timeout");
    }

    [Fact]
    public async Task ANetworkFailure_FailsTheSend_AndLogsOnlyTheKindOfFailure()
    {
        _brevo.Fail(new HttpRequestException(HttpRequestError.ConnectionError, "falha com segredo no texto https://api.brevo.com/v3"));

        var result = await Sender().Send(Phone, Code, CancellationToken.None);

        ShouldBeAFailedSend(result);
        _brevo.Calls.Should().ContainSingle();
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4005);
        entry.Properties["Reason"].Should().Be("ConnectionError");
        entry.Message.Should().NotContain("segredo no texto");
        entry.Exception.Should().BeNull("a exceção traz o texto do erro, que pode ter detalhes do endereço");
    }

    [Fact]
    public async Task TheCallersCancellation_IsRethrown_NotTurnedIntoAFailedSend()
    {
        _brevo.NeverAnswer();
        using var cancellation = new CancellationTokenSource();
        var sending = Sender().Send(Phone, Code, cancellation.Token);

        await cancellation.CancelAsync();

        var act = async () => await sending;
        await act.Should().ThrowAsync<OperationCanceledException>();
        _sink.Entries.Should().BeEmpty("quem cancelou não quer um evento de erro");
    }

    [Fact]
    public async Task ACancellationBeforeTheSend_IsRethrownToo()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var act = () => Sender().Send(Phone, Code, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(HttpStatusCode.Created)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task NothingSensitive_EndsUpInTheLog_WhateverTheAnswer(HttpStatusCode status)
    {
        _brevo.Answer(status, $$"""{"messageId":99,"code":"eco","message":"{{ApiKey}} {{Code}} {{Phone.E164}}","eco":"{{ApiKey}} {{Code}} {{Phone.E164}}"}""");

        await Sender().Send(Phone, Code, CancellationToken.None);
        _brevo.Fail(new HttpRequestException(HttpRequestError.SecureConnectionError, ApiKey + Code + Phone.E164));
        await Sender().Send(Phone, Code, CancellationToken.None);

        var everything = string.Join('\n', _sink.Entries.Select(entry =>
            entry.Message + " " + string.Join(' ', entry.Properties.Select(pair => $"{pair.Key}={pair.Value}")) + " " + entry.Exception));
        everything.Should().NotContain(ApiKey).And.NotContain(Code).And.NotContain(Phone.E164).And.NotContain("991234567");
        everything.Should().NotContain("Zelafy: seu codigo", "o texto do SMS carrega o código");
    }

    [Theory]
    [InlineData("")]
    [InlineData("12 34")]
    [InlineData("abcdef")]
    [InlineData("12345a")]
    [InlineData("1234567890123")]
    [InlineData("١٢٣٤٥٦")]
    public async Task ACodeThatIsNotShortDigits_IsRefusedBeforeAnythingIsSent(string code)
    {
        var act = () => Sender().Send(Phone, code, CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<ArgumentException>();
        thrown.Which.Message.Should().NotContain(code.Length == 0 ? "\0" : code, "o código é segredo");
        _brevo.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task NullArguments_AreRefused()
    {
        var sender = Sender();

        var withoutPhone = () => sender.Send(null!, Code, CancellationToken.None);
        var withoutCode = () => sender.Send(Phone, null!, CancellationToken.None);

        await withoutPhone.Should().ThrowAsync<ArgumentNullException>();
        await withoutCode.Should().ThrowAsync<ArgumentNullException>();
        _brevo.Calls.Should().BeEmpty();
    }

    [Fact]
    public void TheSenderAndItsHttpClient_AreNamedForTheRegistration()
    {
        BrevoOtpSender.HttpClientName.Should().Be("brevo-sms");
        BrevoOtpSender.BaseAddress.Should().Be(new Uri("https://api.brevo.com/"));
    }
}
