using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Cqrs.Behaviors;
using Zelafy.SharedKernel.Results;
using static Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors.BehaviorHelpers;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

public class LoggingBehaviorTests
{
    // Contrato com os painéis e alertas: o nível e o id do evento de cada desfecho.
    private const int CompletedEvent = 1001;
    private const int FailedEvent = 1002;
    private const int ThrewEvent = 1003;
    private const int CanceledEvent = 1004;

    private readonly CallLog _log = new();
    private readonly LogSink _sink = new();
    private readonly ManualTimeProvider _time = new();

    public static TheoryData<ErrorType, LogLevel> FailureLevels => new()
    {
        { ErrorType.Validation, LogLevel.Information },
        { ErrorType.NotFound, LogLevel.Information },
        { ErrorType.Conflict, LogLevel.Information },
        { ErrorType.Unauthorized, LogLevel.Warning },
        { ErrorType.Forbidden, LogLevel.Warning },
        { ErrorType.Failure, LogLevel.Error },
    };

    [Fact]
    public async Task Handle_OnSuccess_LogsTheOutcomeAndTheElapsedTime()
    {
        var result = await Command().Handle(new ProbeCommand(), TakingTime(25, Result.Success()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Information);
        entry.EventId.Should().Be(CompletedEvent);
        entry.Message.Should().Contain("ProbeCommand");
        entry.Properties["Kind"].Should().Be("Command");
        entry.Properties["Request"].Should().Be("ProbeCommand");
        entry.Properties["Outcome"].Should().Be("success");
        entry.Properties["ElapsedMs"].Should().Be(25d);
        entry.Properties.Should().NotContainKey("ErrorCode");
    }

    [Fact]
    public async Task Handle_OnAQuerySuccess_LogsOnlyAtDebug()
    {
        var behavior = new LoggingBehavior<ProbeQuery, Result<int>>(new RecordingLogger<ProbeQuery>(_sink), _time);

        await behavior.Handle(new ProbeQuery(), Next(_log, Result.Success(1)), CancellationToken.None);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Debug);
        entry.Properties["Kind"].Should().Be("Query");
        entry.Properties["Request"].Should().Be("ProbeQuery");
    }

    [Theory]
    [MemberData(nameof(FailureLevels))]
    public async Task Handle_OnAFailedResult_LogsTheErrorAtTheLevelOfItsType(ErrorType type, LogLevel expected)
    {
        var error = ErrorOf(type);
        var failure = Result.Failure(error);

        var result = await Command().Handle(new ProbeCommand(), Next(_log, failure), CancellationToken.None);

        result.Should().BeSameAs(failure);
        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(expected);
        entry.EventId.Should().Be(FailedEvent);
        entry.Properties["Outcome"].Should().Be("failure");
        entry.Properties["ErrorCode"].Should().Be(error.Code);
        entry.Properties["ErrorType"].Should().Be(type.ToString());
        entry.Exception.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenTheNextStepThrows_LogsAnErrorWithTheExceptionAndRethrows()
    {
        var boom = new InvalidOperationException("boom");

        var act = () => Command().Handle(new ProbeCommand(), Throwing<Result>(_log, boom), CancellationToken.None);

        (await act.Should().ThrowExactlyAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Error);
        entry.EventId.Should().Be(ThrewEvent);
        entry.Exception.Should().BeSameAs(boom);
        entry.Properties["Outcome"].Should().Be("exception");
        entry.Properties.Should().ContainKey("ElapsedMs");
    }

    [Fact]
    public async Task Handle_WhenTheRequestWasCanceled_LogsInformationAndRethrows()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var canceled = new OperationCanceledException(source.Token);

        var act = () => Command().Handle(new ProbeCommand(), Throwing<Result>(_log, canceled), source.Token);

        await act.Should().ThrowExactlyAsync<OperationCanceledException>();
        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Information);
        entry.EventId.Should().Be(CanceledEvent);
        entry.Properties["Outcome"].Should().Be("canceled");
    }

    [Fact]
    public async Task Handle_WhenACancellationWasNotRequested_TreatsItAsAnError()
    {
        // Um OperationCanceledException sem o token cancelado é um tempo esgotado de verdade (por exemplo, de uma chamada externa).
        var timeout = new OperationCanceledException("timeout");

        var act = () => Command().Handle(new ProbeCommand(), Throwing<Result>(_log, timeout), CancellationToken.None);

        await act.Should().ThrowExactlyAsync<OperationCanceledException>();
        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["Outcome"].Should().Be("exception");
    }

    [Fact]
    public async Task Handle_NeverLogsTheContentOfTheRequest()
    {
        // O pedido pode trazer dado pessoal (LGPD) e o repositório é público: o log só conhece o nome do pedido.
        const string name = "pessoa-ficticia";
        const string secret = "valor-sigiloso-123";
        var request = new RegisterPerson(name, secret);
        var behavior = new LoggingBehavior<RegisterPerson, Result<Guid>>(new RecordingLogger<RegisterPerson>(_sink), _time);

        await behavior.Handle(request, Next(_log, Result.Success(Guid.NewGuid())), CancellationToken.None);
        await behavior.Handle(request, Next(_log, Result.Failure<Guid>(ErrorOf(ErrorType.Validation))), CancellationToken.None);
        var act = () => behavior.Handle(request, Throwing<Result<Guid>>(_log, new InvalidOperationException("boom")), CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();

        _sink.Entries.Should().HaveCount(3);
        foreach (var entry in _sink.Entries)
        {
            entry.Message.Should().NotContain(name).And.NotContain(secret);
            entry.Properties.Values.Select(value => value?.ToString()).Should()
                .NotContain(value => value != null && (value.Contains(name) || value.Contains(secret)));
        }
    }

    [Fact]
    public void Constructor_WithoutALogger_Throws()
    {
        var act = () => new LoggingBehavior<ProbeCommand, Result>(null!, _time);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_WithoutATimeProvider_Throws()
    {
        var act = () => new LoggingBehavior<ProbeCommand, Result>(new RecordingLogger<ProbeCommand>(_sink), null!);

        act.Should().Throw<ArgumentNullException>();
    }

    private LoggingBehavior<ProbeCommand, Result> Command()
        => new(new RecordingLogger<ProbeCommand>(_sink), _time);

    // O próximo passo "demora" o tempo dado: o relógio manual anda só aqui.
    private RequestHandlerDelegate<Result> TakingTime(int milliseconds, Result result)
        => () =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
            return Task.FromResult(result);
        };
}
