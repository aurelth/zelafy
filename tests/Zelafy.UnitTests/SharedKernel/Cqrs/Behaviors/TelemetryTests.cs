using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Cqrs.Behaviors;
using Zelafy.SharedKernel.Results;
using static Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors.BehaviorHelpers;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

/// <summary>
/// Os ouvintes de atividade e de métrica valem para o processo inteiro; por isso estes testes
/// usam pedidos só deles (<see cref="TelemetryCommand"/> e <see cref="TelemetryQuery"/>) e filtram por esse nome.
/// </summary>
public sealed class TelemetryTests : IDisposable
{
    private readonly CallLog _log = new();
    private readonly ManualTimeProvider _time = new();
    private readonly List<Activity> _activities = [];
    private readonly List<Measurement> _measurements = [];
    private readonly ActivityListener _activityListener;
    private readonly MeterListener _meterListener;

    public TelemetryTests()
    {
        _activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == CqrsTelemetry.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (IsOurs(activity.GetTagItem(CqrsTelemetry.RequestNameTag)))
                {
                    lock (_activities)
                    {
                        _activities.Add(activity);
                    }
                }
            },
        };
        ActivitySource.AddActivityListener(_activityListener);

        _meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == CqrsTelemetry.Name)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        _meterListener.SetMeasurementEventCallback<long>(
            (instrument, value, tags, _) => Record(instrument, value, tags));
        _meterListener.SetMeasurementEventCallback<double>(
            (instrument, value, tags, _) => Record(instrument, value, tags));
        _meterListener.Start();
    }

    public void Dispose()
    {
        _activityListener.Dispose();
        _meterListener.Dispose();
    }

    [Fact]
    public async Task Handle_StartsAnActivityNamedAfterTheCommandAndTagsIt()
    {
        await Command().Handle(new TelemetryCommand(), Next(_log, Result.Success()), CancellationToken.None);

        var activity = _activities.Should().ContainSingle().Which;
        activity.OperationName.Should().Be("Command TelemetryCommand");
        activity.GetTagItem(CqrsTelemetry.RequestNameTag).Should().Be("TelemetryCommand");
        activity.GetTagItem(CqrsTelemetry.RequestKindTag).Should().Be("Command");
        activity.GetTagItem(CqrsTelemetry.OutcomeTag).Should().Be("success");
        activity.Status.Should().NotBe(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task Handle_ForAQuery_NamesTheActivityAfterTheQuery()
    {
        var behavior = new LoggingBehavior<TelemetryQuery, Result<int>>(NullLogger<TelemetryQuery>.Instance, _time);

        await behavior.Handle(new TelemetryQuery(), Next(_log, Result.Success(1)), CancellationToken.None);

        var activity = _activities.Should().ContainSingle().Which;
        activity.OperationName.Should().Be("Query TelemetryQuery");
        activity.GetTagItem(CqrsTelemetry.RequestKindTag).Should().Be("Query");
    }

    [Fact]
    public async Task Handle_KeepsTheActivityCurrentWhileTheNextStepRuns()
    {
        // As chamadas de dentro (banco, HTTP) viram filhas da atividade do pedido.
        string? currentDuringNext = null;
        Task<Result> NextStep()
        {
            currentDuringNext = Activity.Current?.OperationName;
            return Task.FromResult(Result.Success());
        }

        await Command().Handle(new TelemetryCommand(), NextStep, CancellationToken.None);

        currentDuringNext.Should().Be("Command TelemetryCommand");
    }

    [Fact]
    public async Task Handle_OnAFailedResult_MarksTheActivityAsAnErrorWithTheCode()
    {
        var error = ErrorOf(ErrorType.Conflict);

        await Command().Handle(new TelemetryCommand(), Next(_log, Result.Failure(error)), CancellationToken.None);

        var activity = _activities.Should().ContainSingle().Which;
        activity.Status.Should().Be(ActivityStatusCode.Error);
        activity.GetTagItem(CqrsTelemetry.OutcomeTag).Should().Be("failure");
        activity.GetTagItem(CqrsTelemetry.ErrorCodeTag).Should().Be(error.Code);
    }

    [Fact]
    public async Task Handle_WhenTheNextStepThrows_MarksTheActivityAsAnError()
    {
        await HandleAThrowingCommand();

        var activity = _activities.Should().ContainSingle().Which;
        activity.Status.Should().Be(ActivityStatusCode.Error);
        activity.GetTagItem(CqrsTelemetry.OutcomeTag).Should().Be("exception");
    }

    [Fact]
    public async Task Handle_CountsTheRequestAndRecordsItsDuration()
    {
        await Command().Handle(new TelemetryCommand(), TakingTime(25), CancellationToken.None);

        var count = _measurements.Should().ContainSingle(m => m.Instrument == CqrsTelemetry.RequestCountName).Which;
        count.Value.Should().Be(1d);
        count.Tags[CqrsTelemetry.RequestNameTag].Should().Be("TelemetryCommand");
        count.Tags[CqrsTelemetry.RequestKindTag].Should().Be("Command");
        count.Tags[CqrsTelemetry.OutcomeTag].Should().Be("success");

        var duration = _measurements.Should().ContainSingle(m => m.Instrument == CqrsTelemetry.RequestDurationName).Which;
        duration.Value.Should().Be(25d);
        duration.Unit.Should().Be("ms");
        duration.Tags[CqrsTelemetry.OutcomeTag].Should().Be("success");
    }

    [Fact]
    public async Task Handle_OnAFailedResult_CountsItAsAFailureWithoutTheErrorCodeTag()
    {
        // O código do erro fica só na atividade: como tag de métrica, cada código novo criaria uma série nova.
        await Command().Handle(
            new TelemetryCommand(),
            Next(_log, Result.Failure(ErrorOf(ErrorType.NotFound))),
            CancellationToken.None);

        var count = _measurements.Should().ContainSingle(m => m.Instrument == CqrsTelemetry.RequestCountName).Which;
        count.Tags[CqrsTelemetry.OutcomeTag].Should().Be("failure");
        count.Tags.Should().NotContainKey(CqrsTelemetry.ErrorCodeTag);
    }

    [Fact]
    public async Task Handle_WhenTheNextStepThrows_CountsItAsAnException()
    {
        await HandleAThrowingCommand();

        _measurements.Where(m => m.Instrument == CqrsTelemetry.RequestCountName).Should().ContainSingle()
            .Which.Tags[CqrsTelemetry.OutcomeTag].Should().Be("exception");
        _measurements.Should().Contain(m => m.Instrument == CqrsTelemetry.RequestDurationName);
    }

    private async Task HandleAThrowingCommand()
    {
        var act = () => Command().Handle(
            new TelemetryCommand(),
            Throwing<Result>(_log, new InvalidOperationException("boom")),
            CancellationToken.None);

        await act.Should().ThrowExactlyAsync<InvalidOperationException>();
    }

    private LoggingBehavior<TelemetryCommand, Result> Command()
        => new(NullLogger<TelemetryCommand>.Instance, _time);

    private RequestHandlerDelegate<Result> TakingTime(int milliseconds)
        => () =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
            return Task.FromResult(Result.Success());
        };

    private static bool IsOurs(object? requestName)
        => requestName is nameof(TelemetryCommand) or nameof(TelemetryQuery);

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value);
        if (!copy.TryGetValue(CqrsTelemetry.RequestNameTag, out var name) || !IsOurs(name))
        {
            return;
        }

        lock (_measurements)
        {
            _measurements.Add(new Measurement(instrument.Name, instrument.Unit, value, copy));
        }
    }

    private sealed record Measurement(string Instrument, string? Unit, double Value, Dictionary<string, object?> Tags);
}
