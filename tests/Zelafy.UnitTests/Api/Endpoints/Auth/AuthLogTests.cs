using Microsoft.Extensions.Logging;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Api.Endpoints.Auth;

public class AuthLogTests
{
    // Contrato com os painéis e alertas: o id do evento do teto de SMS.
    private const int SmsCapacityEvent = 2004;

    private readonly LogSink _sink = new();

    private void Log(LoginCodeRequestStatus status) => AuthLog.SmsCapacityRefusal(new RecordingLogger<AuthEndpoints>(_sink), status);

    [Theory]
    [InlineData(LoginCodeRequestStatus.HourlySmsLimitReached, "hour")]
    [InlineData(LoginCodeRequestStatus.DailySmsLimitReached, "day")]
    [InlineData(LoginCodeRequestStatus.SmsBusy, "busy")]
    public void ARefusalByTheSmsCap_IsLoggedOnceAsAWarning_WithOnlyTheReason(LoginCodeRequestStatus status, string reason)
    {
        Log(status);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.EventId.Should().Be(SmsCapacityEvent);
        entry.Properties["Reason"].Should().Be(reason);
        entry.Properties.Keys.Should().BeEquivalentTo(["Reason", "{OriginalFormat}"], "nada além do motivo: nunca o celular nem o endereço");
    }

    [Theory]
    [InlineData(LoginCodeRequestStatus.Sent)]
    [InlineData(LoginCodeRequestStatus.WaitToResend)]
    [InlineData(LoginCodeRequestStatus.TooManyRequests)]
    [InlineData(LoginCodeRequestStatus.Locked)]
    public void TheOtherResults_AreNotLogged(LoginCodeRequestStatus status)
    {
        Log(status);

        _sink.Entries.Should().BeEmpty();
    }
}
