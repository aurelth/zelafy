using Microsoft.Extensions.Logging;
using Npgsql;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>A transação compartilhada contra um PostgreSQL de verdade: cada teste usa o próprio host e os próprios ids.</summary>
public sealed class AtomicWorkTests(PersistenceDatabase fixture)
    : DatabaseTestsBase(fixture), IClassFixture<PersistenceDatabase>
{
    [Fact]
    public async Task Commit_MakesTheWorkPermanent()
    {
        var id = Guid.NewGuid();

        await InScope(async (work, session) =>
        {
            await work.Begin(CancellationToken.None);
            await session.InsertItem(id, "kept");
            await work.Commit(CancellationToken.None);
        });

        (await ItemsOutside(id)).Should().Be(1);
    }

    [Fact]
    public async Task Rollback_DiscardsTheWork()
    {
        var id = Guid.NewGuid();

        await InScope(async (work, session) =>
        {
            await work.Begin(CancellationToken.None);
            await session.InsertItem(id, "discarded");
            await work.Rollback(CancellationToken.None);
        });

        (await ItemsOutside(id)).Should().Be(0);
    }

    [Fact]
    public async Task Begin_WhileOneIsOpen_IsRefusedAndTheFirstOneSurvives()
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await work.Begin(CancellationToken.None);

        var second = () => work.Begin(CancellationToken.None);

        (await second.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("Já existe uma transação");
        session.Transaction.Should().NotBeNull("a transação original continua valendo");
        await work.Rollback(CancellationToken.None);
    }

    [Fact]
    public async Task Rollback_AfterCommitOrTwice_UndoesNothingAndDoesNotThrow()
    {
        var id = Guid.NewGuid();

        await InScope(async (work, session) =>
        {
            await work.Begin(CancellationToken.None);
            await session.InsertItem(id, "kept");
            await work.Commit(CancellationToken.None);

            await work.Rollback(CancellationToken.None);
            await work.Rollback(CancellationToken.None);
        });

        (await ItemsOutside(id)).Should().Be(1);
    }

    [Fact]
    public async Task ASecondTransaction_CanFollowTheFirstInTheSameScope()
    {
        var kept = Guid.NewGuid();
        var discarded = Guid.NewGuid();

        await InScope(async (work, session) =>
        {
            await work.Begin(CancellationToken.None);
            await session.InsertItem(kept, "first");
            await work.Commit(CancellationToken.None);

            await work.Begin(CancellationToken.None);
            await session.InsertItem(discarded, "second");
            await work.Rollback(CancellationToken.None);
        });

        (await ItemsOutside(kept)).Should().Be(1);
        (await ItemsOutside(discarded)).Should().Be(0);
    }

    [Fact]
    public async Task TheSession_ExposesTheTransactionOnlyWhileItIsOpen()
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        session.Transaction.Should().BeNull("antes do Begin");

        await work.Begin(CancellationToken.None);
        session.Transaction.Should().NotBeNull();
        await work.Commit(CancellationToken.None);
        session.Transaction.Should().BeNull("depois do Commit");

        await work.Begin(CancellationToken.None);
        await work.Rollback(CancellationToken.None);
        session.Transaction.Should().BeNull("depois do Rollback");
    }

    [Fact]
    public async Task TheTransaction_RunsOnTheSameConnectionTheSessionHandsOut()
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);

        await work.Begin(CancellationToken.None);
        var connection = await session.GetOpenConnection(CancellationToken.None);

        session.Transaction!.Connection.Should().BeSameAs(connection);
        (await session.GetOpenConnection(CancellationToken.None)).Should().BeSameAs(connection);
        await work.Rollback(CancellationToken.None);
    }

    [Fact]
    public async Task Reads_WithoutATransaction_UseTheSessionConnection()
    {
        var id = Guid.NewGuid();
        await Database.Execute($"INSERT INTO items (id, name) VALUES ('{id}', 'seen')");
        await using var scope = Host.CreateScope();
        var (_, session) = Services(scope);

        (await session.CountItems(id)).Should().Be(1);
        session.Transaction.Should().BeNull();
    }

    [Fact]
    public async Task TwoScopes_NeverSeeEachOthersUncommittedWork()
    {
        var id = Guid.NewGuid();
        await using var first = Host.CreateScope();
        await using var second = Host.CreateScope();
        var (firstWork, firstSession) = Services(first);
        var (_, secondSession) = Services(second);

        await firstWork.Begin(CancellationToken.None);
        await firstSession.InsertItem(id, "uncommitted");

        (await secondSession.CountItems(id)).Should().Be(0);
        (await firstSession.BackendPid()).Should().NotBe(await secondSession.BackendPid());

        await firstWork.Commit(CancellationToken.None);
        (await secondSession.CountItems(id)).Should().Be(1);
    }

    [Fact]
    public async Task EndingTheScopeWithAnOpenTransaction_UndoesItAndWarns()
    {
        var id = Guid.NewGuid();

        await InScope(async (work, session) =>
        {
            await work.Begin(CancellationToken.None);
            await session.InsertItem(id, "forgotten");
        });

        (await ItemsOutside(id)).Should().Be(0);
        Host.Logs.Records.Should().ContainSingle(record => record.EventId == 3001)
            .Which.Level.Should().Be(LogLevel.Warning);
    }

    [Fact]
    public async Task EndingTheScopeSynchronouslyWithAnOpenTransaction_UndoesItAndWarns()
    {
        var id = Guid.NewGuid();
        var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await work.Begin(CancellationToken.None);
        await session.InsertItem(id, "forgotten");

        scope.Dispose();

        (await ItemsOutside(id)).Should().Be(0);
        Host.Logs.Records.Should().ContainSingle(record => record.EventId == 3001);
    }

    [Fact]
    public async Task EndingTheScopeAfterTheCommit_DoesNotWarn()
    {
        await using (var scope = Host.CreateScope())
        {
            var (work, _) = Services(scope);
            await work.Begin(CancellationToken.None);
            await work.Commit(CancellationToken.None);
        }

        Host.Logs.Records.Should().NotContain(record => record.EventId == 3001);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EndingTheScope_ReturnsTheConnectionToThePool(bool asynchronously)
    {
        // Um pool de uma conexão só: se o primeiro escopo a retivesse, o segundo esperaria o prazo e falharia.
        var single = new NpgsqlConnectionStringBuilder(Database.ConnectionString) { MaxPoolSize = 1, Timeout = 3 };
        await using var host = PersistenceHost.For(single.ConnectionString);

        var first = host.CreateScope();
        var pid = await Services(first).Session.BackendPid();
        if (asynchronously)
        {
            await first.DisposeAsync();
        }
        else
        {
            first.Dispose();
        }

        await using var second = host.CreateScope();
        (await Services(second).Session.BackendPid()).Should().Be(pid, "a mesma conexão voltou ao pool e foi reaproveitada");
    }

    [Fact]
    public async Task Commit_ThatTheDatabaseRefuses_ThrowsAndTheLaterRollbackFindsNothing()
    {
        var value = Guid.NewGuid().ToString();
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await work.Begin(CancellationToken.None);
        await session.InsertTag(Guid.NewGuid(), value);
        await session.InsertTag(Guid.NewGuid(), value);

        // A restrição é adiada: o banco só reclama do valor repetido na hora de confirmar.
        var commit = () => work.Commit(CancellationToken.None);

        (await commit.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        session.Transaction.Should().BeNull();

        await work.Invoking(w => w.Rollback(CancellationToken.None)).Should().NotThrowAsync();
        (await Database.Scalar<long>("SELECT count(*) FROM tags WHERE value = @value", new NpgsqlParameter("value", value)))
            .Should().Be(0);
        Host.Logs.Records.Should().NotContain(record => record.EventId == 3002, "não havia nada a desfazer");

        await work.Begin(CancellationToken.None);
        await work.Commit(CancellationToken.None);
    }

    [Fact]
    public async Task Rollback_WhenTheConnectionWasKilled_DoesNotThrowAndTheSessionHeals()
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await work.Begin(CancellationToken.None);
        var pid = await session.BackendPid();
        await KillBackend(pid);

        var rollback = () => work.Rollback(CancellationToken.None);

        await rollback.Should().NotThrowAsync();
        session.Transaction.Should().BeNull();
        (await session.BackendPid()).Should().NotBe(pid, "o escopo trocou a conexão perdida por outra");
        Host.Logs.Records.Should().ContainSingle(record => record.EventId == 3002)
            .Which.Level.Should().Be(LogLevel.Warning);
        Host.Logs.Records.Should().NotContain(
            record => record.Everything.Contains(Database.ConnectionString, StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetOpenConnection_WhenTheTransactionConnectionWasLost_IsRefusedUntilTheRollback()
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await work.Begin(CancellationToken.None);
        await KillBackend(await session.BackendPid());

        // Um comando na conexão morta a quebra; abrir outra no meio da transação escondiria que ela se perdeu.
        await session.Invoking(s => s.BackendPid()).Should().ThrowAsync<NpgsqlException>();
        var reopen = async () => await session.GetOpenConnection(CancellationToken.None);

        await reopen.Should().ThrowAsync<InvalidOperationException>();

        await work.Rollback(CancellationToken.None);
        await reopen.Should().NotThrowAsync();
    }

    // O pg_terminate_backend só envia o sinal; espera o servidor encerrar de fato, para o teste não depender da pressa.
    private async Task KillBackend(int pid)
    {
        await Database.Scalar<bool>("SELECT pg_terminate_backend(@pid)", new NpgsqlParameter("pid", pid));

        var deadline = Environment.TickCount64 + 5_000;
        while (await Database.Scalar<long>("SELECT count(*) FROM pg_stat_activity WHERE pid = @pid", new NpgsqlParameter("pid", pid)) > 0)
        {
            (Environment.TickCount64 > deadline).Should().BeFalse("o servidor deveria ter encerrado a conexão");
            await Task.Delay(20);
        }
    }
}
