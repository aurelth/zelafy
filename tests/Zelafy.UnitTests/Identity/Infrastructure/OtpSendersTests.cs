using Microsoft.Extensions.Logging;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.SharedKernel.Results;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class OtpSendersTests
{
    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;
    private readonly LogSink _sink = new();

    [Fact]
    public async Task TheLoggingSender_SucceedsAndWritesTheCodeAtWarningLevel()
    {
        var sender = new LoggingOtpSender(new RecordingLogger<LoggingOtpSender>(_sink));

        var result = await sender.Send(Phone, "123456", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4001);
        entry.Level.Should().Be(LogLevel.Warning, "o código no log é só de desenvolvimento: não pode passar despercebido");
        entry.Message.Should().Contain("123456");
    }

    [Fact]
    public async Task TheLoggingSender_LogsTheMaskedPhone_NeverTheWholeNumber()
    {
        var sender = new LoggingOtpSender(new RecordingLogger<LoggingOtpSender>(_sink));

        await sender.Send(Phone, "123456", CancellationToken.None);

        var message = _sink.Entries.Single().Message;
        message.Should().Contain(Phone.Masked);
        message.Should().NotContain(Phone.E164);
        message.Should().NotContain("99123-4567");
    }

    [Fact]
    public async Task TheUnavailableSender_FailsClosed_AndNeverClaimsToHaveSent()
    {
        var sender = new UnavailableOtpSender(new RecordingLogger<UnavailableOtpSender>(_sink));

        var result = await sender.Send(Phone, "123456", CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
    }

    [Fact]
    public async Task TheUnavailableSender_LogsAnErrorWithoutTheCodeOrThePhone()
    {
        var sender = new UnavailableOtpSender(new RecordingLogger<UnavailableOtpSender>(_sink));

        await sender.Send(Phone, "123456", CancellationToken.None);

        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4002);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Message.Should().NotContain("123456");
        entry.Message.Should().NotContain(Phone.E164);
        entry.Properties.Values.Should().NotContain(value => value != null && value.ToString()!.Contains("123456"));
    }

    [Fact]
    public async Task TheLoggingSender_RefusesNullArguments()
    {
        var sender = new LoggingOtpSender(new RecordingLogger<LoggingOtpSender>(_sink));

        var withoutPhone = () => sender.Send(null!, "123456", CancellationToken.None);
        var withoutCode = () => sender.Send(Phone, null!, CancellationToken.None);

        await withoutPhone.Should().ThrowAsync<ArgumentNullException>();
        await withoutCode.Should().ThrowAsync<ArgumentNullException>();
    }
}
