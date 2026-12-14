using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Persistence;
using Zelafy.SharedKernel.Persistence;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Persistence;

public class MigrationRunnerTests
{
    private readonly LogSink _sink = new();
    private readonly List<string> _calls = [];

    private MigrationRunner Runner(bool migrateOnStart, params FakeMigrator[] migrators)
        => Runner(migrateOnStart, new FakeLock(_calls), migrators);

    private MigrationRunner Runner(bool migrateOnStart, FakeLock migrationLock, params FakeMigrator[] migrators)
        => new(
            migrators,
            migrationLock,
            Options.Create(new PostgresOptions { ConnectionString = PersistenceSetup.ValidConnectionString, MigrateOnStart = migrateOnStart }),
            new RecordingLogger<MigrationRunner>(_sink));

    private FakeMigrator Migrator(string module, Exception? failure = null) => new(module, _calls, failure);

    [Fact]
    public void ByDefault_NoMigrationRunsOnStart()
    {
        new PostgresOptions().MigrateOnStart.Should().BeFalse(
            "migrar no boot é opt-in: nos ambientes de verdade o deploy decide");
    }

    [Fact]
    public async Task WithTheFlagOff_NothingMigratesAndNothingIsLogged()
    {
        await Runner(false, Migrator("A"), Migrator("B")).StartAsync(CancellationToken.None);

        _calls.Should().BeEmpty("com a flag desligada nem a trava do banco é pedida");
        _sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task WithTheFlagOn_EveryModuleMigratesInTheOrderItWasRegistered()
    {
        await Runner(true, Migrator("Identity"), Migrator("Marketplace"), Migrator("Payments")).StartAsync(CancellationToken.None);

        _calls.Should().Equal("lock", "Identity", "Marketplace", "Payments", "unlock");
    }

    [Fact]
    public async Task TheLock_IsHeldWhileEveryModuleMigratesAndReleasedAfterTheLastOne()
    {
        await Runner(true, Migrator("A"), Migrator("B")).StartAsync(CancellationToken.None);

        _calls.Should().Equal("lock", "A", "B", "unlock");
    }

    [Fact]
    public async Task TheLock_IsReleasedEvenWhenAMigrationFails()
    {
        var act = () => Runner(true, Migrator("A", new InvalidOperationException("boom"))).StartAsync(CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _calls.Should().Equal("lock", "A", "unlock");
    }

    [Fact]
    public async Task WithoutTheLock_NoModuleMigrates_TheFailureIsLoggedAsCritical_AndTheStartupStops()
    {
        var boom = new InvalidOperationException("sem banco");
        var failingLock = new FakeLock(_calls, boom);

        var act = () => Runner(true, failingLock, Migrator("A")).StartAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        _calls.Should().Equal("lock");
        var entry = _sink.Entries.Should().ContainSingle(entry => entry.EventId == 3007).Subject;
        entry.Level.Should().Be(LogLevel.Critical);
        entry.Exception.Should().BeSameAs(boom);
        _sink.Entries.Should().NotContain(entry => entry.EventId == 3004 || entry.EventId == 3006);
    }

    [Fact]
    public async Task ACancellationWhileWaitingForTheLock_IsNotReportedAsAFailure()
    {
        var failingLock = new FakeLock(_calls, new OperationCanceledException());

        var act = () => Runner(true, failingLock, Migrator("A")).StartAsync(CancellationToken.None);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task EachModule_LogsTheStartAndTheEndWithItsName()
    {
        await Runner(true, Migrator("Identity")).StartAsync(CancellationToken.None);

        _sink.Entries.Should().HaveCount(2);
        _sink.Entries[0].EventId.Should().Be(3004);
        _sink.Entries[0].Level.Should().Be(LogLevel.Information);
        _sink.Entries[0].Properties["Module"].Should().Be("Identity");
        _sink.Entries[1].EventId.Should().Be(3005);
        _sink.Entries[1].Level.Should().Be(LogLevel.Information);
        _sink.Entries[1].Properties["Module"].Should().Be("Identity");
        _sink.Entries[1].Properties["ElapsedMs"].Should().BeOfType<long>();
    }

    [Fact]
    public async Task AFailure_StopsTheStartup_LogsCriticalAndSkipsTheNextModules()
    {
        var boom = new InvalidOperationException("boom");

        var act = () => Runner(true, Migrator("A"), Migrator("B", boom), Migrator("C")).StartAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        _calls.Should().Equal("lock", "A", "B", "unlock");
        var failure = _sink.Entries.Should().ContainSingle(entry => entry.EventId == 3006).Subject;
        failure.Level.Should().Be(LogLevel.Critical);
        failure.Exception.Should().BeSameAs(boom);
        failure.Properties["Module"].Should().Be("B");
        _sink.Entries.Should().NotContain(entry => entry.EventId == 3005 && (string?)entry.Properties["Module"] == "B");
    }

    [Fact]
    public async Task ACancellation_IsNotReportedAsAFailedMigration()
    {
        var act = () => Runner(true, Migrator("A", new OperationCanceledException())).StartAsync(CancellationToken.None);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _sink.Entries.Should().NotContain(entry => entry.EventId == 3006);
    }

    [Fact]
    public async Task Stopping_DoesNothing()
    {
        var runner = Runner(true, Migrator("A"));

        await runner.StopAsync(CancellationToken.None);

        _calls.Should().BeEmpty();
    }

    [Fact]
    public void ThePersistenceRegistration_AddsTheRunnerAsAHostedServiceOnlyOnce()
    {
        var services = PersistenceSetup.Services(PersistenceSetup.ValidConnectionString);
        services.AddPersistence(PersistenceSetup.Configuration(PersistenceSetup.ValidConnectionString));

        services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
            .Should().ContainSingle().Which.ImplementationType.Should().Be(typeof(MigrationRunner));
    }

    private sealed class FakeLock(List<string> calls, Exception? failure = null) : IMigrationLock
    {
        public Task<IAsyncDisposable> Acquire(CancellationToken cancellationToken)
        {
            calls.Add("lock");
            return failure is null
                ? Task.FromResult<IAsyncDisposable>(new Held(calls))
                : Task.FromException<IAsyncDisposable>(failure);
        }

        private sealed class Held(List<string> calls) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                calls.Add("unlock");
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeMigrator(string module, List<string> calls, Exception? failure) : IModuleMigrator
    {
        public string Module => module;

        public Task Migrate(CancellationToken cancellationToken)
        {
            calls.Add(module);
            return failure is null ? Task.CompletedTask : Task.FromException(failure);
        }
    }
}
