using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.Marketplace.Infrastructure.Hires;
using Zelafy.Marketplace.Infrastructure.Notices;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Marketplace;

internal sealed class CountingDispatcher : INoticeDispatcher
{
    public int Calls;

    public Func<int, Task>? OnCall { get; set; }

    public List<CancellationToken> Tokens { get; } = [];

    public async Task<int> DispatchDue(CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref Calls);
        lock (Tokens)
        {
            Tokens.Add(cancellationToken);
        }

        if (OnCall is not null)
        {
            await OnCall(call);
        }

        return 0;
    }
}

public class NoticeWorkerTests
{
    private readonly LogSink _sink = new();

    private readonly CountingDispatcher _dispatcher = new();

    private int _scopesCreated;

    private NoticeWorker Worker(TimeSpan interval)
    {
        var services = new ServiceCollection();
        services.AddScoped<INoticeDispatcher>(_ =>
        {
            Interlocked.Increment(ref _scopesCreated);
            return _dispatcher;
        });
        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new NoticeWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new NoticeDispatchOptions { PollInterval = interval }),
            new RecordingLogger<NoticeWorker>(_sink));
    }

    [Fact]
    public async Task OneRound_AsksTheDispatcherOnce_InsideItsOwnScope()
    {
        await Worker(TimeSpan.FromSeconds(15)).RunOnce(default);

        _dispatcher.Calls.Should().Be(1);
        _scopesCreated.Should().Be(1);
        _sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task EachRound_UsesANewScope_BecauseTheDatabaseLivesPerScope()
    {
        var worker = Worker(TimeSpan.FromSeconds(15));

        await worker.RunOnce(default);
        await worker.RunOnce(default);

        _scopesCreated.Should().Be(2);
    }

    [Fact]
    public async Task ARoundThatFails_IsLoggedWithTheTypeOnly_AndDoesNotThrow()
    {
        _dispatcher.OnCall = _ => throw new InvalidOperationException("connection string com senha 123456 e fone 47999991234");

        var act = () => Worker(TimeSpan.FromSeconds(15)).RunOnce(default);

        await act.Should().NotThrowAsync();
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5101);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Properties["ExceptionType"].Should().Be(nameof(InvalidOperationException));
        (entry.Message + string.Join(' ', entry.Properties.Values)).Should().NotContain("123456").And.NotContain("47999991234");
        entry.Exception.Should().BeNull("a exceção traria o texto interno para o log");
    }

    [Fact]
    public async Task AfterAFailedRound_TheNextRoundStillRuns()
    {
        _dispatcher.OnCall = call => call == 1 ? throw new TimeoutException() : Task.CompletedTask;
        var worker = Worker(TimeSpan.FromSeconds(15));

        await worker.RunOnce(default);
        await worker.RunOnce(default);

        _dispatcher.Calls.Should().Be(2);
        _sink.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task AShutdownDuringARound_IsNotSwallowed()
    {
        using var shutdown = new CancellationTokenSource();
        _dispatcher.OnCall = async _ =>
        {
            await shutdown.CancelAsync();
            shutdown.Token.ThrowIfCancellationRequested();
        };

        var act = () => Worker(TimeSpan.FromSeconds(15)).RunOnce(shutdown.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _sink.Entries.Should().BeEmpty("o desligamento não é uma falha da rodada");
    }

    [Fact]
    public async Task ACancellationThatIsNotAShutdown_CountsAsAFailedRound()
    {
        _dispatcher.OnCall = _ => throw new OperationCanceledException();

        var act = () => Worker(TimeSpan.FromSeconds(15)).RunOnce(default);

        await act.Should().NotThrowAsync();
        _sink.Entries.Should().ContainSingle().Which.EventId.Should().Be(5101);
    }

    [Fact]
    public async Task WithTheIntervalAtZero_TheWorkerDoesNothing_AndSaysSoOnce()
    {
        using var worker = Worker(TimeSpan.Zero);

        await worker.StartAsync(default);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(default);

        _dispatcher.Calls.Should().Be(0);
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5102);
        entry.Level.Should().Be(LogLevel.Information);
    }

    [Fact]
    public async Task TheLoop_RunsRoundsOnItsOwn_AndStopsWhenTheProgramStops()
    {
        using var worker = Worker(TimeSpan.FromMilliseconds(20));
        var enough = new TaskCompletionSource();
        _dispatcher.OnCall = call =>
        {
            if (call >= 3)
            {
                enough.TrySetResult();
            }

            return Task.CompletedTask;
        };

        await worker.StartAsync(default);
        await enough.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(default);
        var callsAtStop = _dispatcher.Calls;
        await Task.Delay(120);

        callsAtStop.Should().BeGreaterThanOrEqualTo(3);
        _dispatcher.Calls.Should().Be(callsAtStop, "depois de parar, nenhuma rodada nova começa");
        _sink.Entries.Should().BeEmpty("parar não é uma falha");
    }

    [Fact]
    public async Task ARoundThatFailsInsideTheLoop_DoesNotStopTheLoop()
    {
        using var worker = Worker(TimeSpan.FromMilliseconds(20));
        var enough = new TaskCompletionSource();
        _dispatcher.OnCall = call =>
        {
            if (call >= 3)
            {
                enough.TrySetResult();
            }

            return call == 1 ? throw new TimeoutException() : Task.CompletedTask;
        };

        await worker.StartAsync(default);
        await enough.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(default);

        _sink.Entries.Should().ContainSingle().Which.EventId.Should().Be(5101);
    }
}

public class NoticeDispatchOptionsTests
{
    private static ValidateOptionsResult Validate(TimeSpan interval)
        => new NoticeDispatchOptionsValidator().Validate(null, new NoticeDispatchOptions { PollInterval = interval });

    [Fact]
    public void ByDefault_TheRoutineLooksEveryFifteenSeconds()
    {
        new NoticeDispatchOptions().PollInterval.Should().Be(TimeSpan.FromSeconds(15));
        Validate(new NoticeDispatchOptions().PollInterval).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("00:00:01")]
    [InlineData("00:00:15")]
    [InlineData("01:00:00")]
    public void ZeroAndAnythingFromOneSecondToOneHour_AreValid(string interval)
    {
        Validate(TimeSpan.Parse(interval, System.Globalization.CultureInfo.InvariantCulture)).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("00:00:00.500")]
    [InlineData("01:00:01")]
    [InlineData("-00:00:05")]
    public void LessThanASecondMoreThanAnHourOrNegative_AreRefused_WithTheNameOfTheSetting(string interval)
    {
        var result = Validate(TimeSpan.Parse(interval, System.Globalization.CultureInfo.InvariantCulture));

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("Marketplace:Notices:PollInterval");
    }

    [Fact]
    public void TheValidator_RefusesANullObject()
    {
        var act = () => new NoticeDispatchOptionsValidator().Validate(null, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void TheSettingIsRead_FromTheSectionOfTheMarketplace()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Marketplace:Notices:PollInterval"] = "00:00:30" })
            .Build();
        var services = new ServiceCollection();
        services.AddMarketplaceModule(configuration);
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IOptions<NoticeDispatchOptions>>().Value.PollInterval.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void ABadSetting_FailsTheStartupValidation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Marketplace:Notices:PollInterval"] = "00:00:00.100" })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment("Dev"));
        services.AddMarketplaceModule(configuration);
        using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void TheRoutineAndItsPieces_AreRegisteredOnce_EvenIfTheModuleIsAddedTwice()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddMarketplaceModule(configuration);
        services.AddMarketplaceModule(configuration);

        services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)).Select(descriptor => descriptor.ImplementationType)
            .Should().Equal(typeof(NoticeWorker), typeof(HireWorker));
        services.Where(descriptor => descriptor.ServiceType == typeof(IValidateOptions<NoticeDispatchOptions>)).Should().ContainSingle();
    }

    [Fact]
    public void TheNoticeRepositoryAndTheDispatcher_AreScoped_BecauseTheyUseTheDatabaseOfTheRequest()
    {
        var services = new ServiceCollection();
        services.AddMarketplaceModule(new ConfigurationBuilder().Build());

        ServiceLifetime LifetimeOf<T>() => services.Single(descriptor => descriptor.ServiceType == typeof(T)).Lifetime;

        LifetimeOf<Zelafy.Marketplace.Application.Abstractions.INoticeRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<INoticeDispatcher>().Should().Be(ServiceLifetime.Scoped);
    }
}
