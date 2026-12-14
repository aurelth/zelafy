using Npgsql;
using Zelafy.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>A trava de migração do banco: quem chega depois espera, e a trava nunca fica presa.</summary>
public class MigrationLockTests
{
    private static readonly TimeSpan NotLongEnough = TimeSpan.FromMilliseconds(700);

    /// <summary>Um banco de teste e a trava sobre ele.</summary>
    private sealed class Setup : IAsyncDisposable
    {
        private Setup(TestDatabase database, NpgsqlDataSource dataSource)
        {
            Database = database;
            DataSource = dataSource;
            Lock = new PostgresMigrationLock(dataSource);
        }

        public TestDatabase Database { get; }

        public NpgsqlDataSource DataSource { get; }

        public PostgresMigrationLock Lock { get; }

        public static async Task<Setup> Create()
        {
            var database = await TestDatabase.Create();
            return new Setup(database, NpgsqlDataSource.Create(database.ConnectionString));
        }

        public async Task<long> AdvisoryLocks()
            => await Database.Scalar<long>(
                "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' "
                + "AND database = (SELECT oid FROM pg_database WHERE datname = current_database())");

        public async ValueTask DisposeAsync()
        {
            await DataSource.DisposeAsync();
            await Database.DisposeAsync();
        }
    }

    [Fact]
    public async Task ASecondProcess_WaitsForTheFirstToFinish()
    {
        await using var setup = await Setup.Create();

        var first = await setup.Lock.Acquire(CancellationToken.None);
        var second = setup.Lock.Acquire(CancellationToken.None);

        (await Task.WhenAny(second, Task.Delay(NotLongEnough)) == second).Should().BeFalse("a trava está com o primeiro");

        await first.DisposeAsync();
        await (await second.WaitAsync(TimeSpan.FromSeconds(10))).DisposeAsync();
    }

    [Fact]
    public async Task TheLock_IsReleasedWhenDisposed_NothingStaysBehind()
    {
        await using var setup = await Setup.Create();

        var held = await setup.Lock.Acquire(CancellationToken.None);
        (await setup.AdvisoryLocks()).Should().Be(1);

        await held.DisposeAsync();

        (await setup.AdvisoryLocks()).Should().Be(0);
    }

    [Fact]
    public async Task AWaitingProcess_CanBeCancelled_AndLeavesNoLockBehind()
    {
        await using var setup = await Setup.Create();
        var first = await setup.Lock.Acquire(CancellationToken.None);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var waiting = () => setup.Lock.Acquire(cancellation.Token);

        await waiting.Should().ThrowAsync<OperationCanceledException>();
        await first.DisposeAsync();
        (await setup.AdvisoryLocks()).Should().Be(0);
    }

    [Fact]
    public async Task WhenTheDatabaseIsUnreachable_TheLockFailsInsteadOfHanging()
    {
        await using var dataSource = NpgsqlDataSource.Create(PersistenceHost.UnreachableConnectionString);

        var act = () => new PostgresMigrationLock(dataSource).Acquire(CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public void TheLockKey_IsTheOneNothingElseInTheProjectUses()
    {
        PostgresMigrationLock.Key.Should().Be(0x5A454C41465901);
    }
}
