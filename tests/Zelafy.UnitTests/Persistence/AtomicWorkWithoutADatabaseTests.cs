using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.UnitTests.Persistence;

/// <summary>
/// O que a transação garante mesmo sem banco: as regras de uso e o que sobra quando o banco não responde.
/// Os testes de integração cobrem o resto, contra um PostgreSQL de verdade.
/// </summary>
public sealed class AtomicWorkWithoutADatabaseTests : IDisposable
{
    private readonly ServiceProvider _provider =
        PersistenceSetup.Provider(PersistenceSetup.Services(PersistenceSetup.UnreachableConnectionString));

    private readonly IServiceScope _scope;

    public AtomicWorkWithoutADatabaseTests() => _scope = _provider.CreateScope();

    private IAtomicWork Work => _scope.ServiceProvider.GetRequiredService<IAtomicWork>();

    private IDbSession Session => _scope.ServiceProvider.GetRequiredService<IDbSession>();

    [Fact]
    public void ANewScope_HasNoTransaction()
    {
        Session.Transaction.Should().BeNull();
    }

    [Fact]
    public async Task Commit_WithoutBegin_IsRefused()
    {
        var act = () => Work.Commit(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("Não há transação");
    }

    [Fact]
    public async Task Rollback_WithoutBegin_DoesNothing()
    {
        var act = () => Work.Rollback(CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Begin_WhenTheDatabaseIsDown_FailsAndLeavesNothingOpen()
    {
        var act = () => Work.Begin(CancellationToken.None);

        await act.Should().ThrowAsync<NpgsqlException>();
        Session.Transaction.Should().BeNull();
    }

    [Fact]
    public async Task Begin_CanBeTriedAgain_AfterItFailed()
    {
        await Work.Invoking(work => work.Begin(CancellationToken.None)).Should().ThrowAsync<NpgsqlException>();

        // Se a primeira tentativa tivesse deixado algo aberto, a segunda diria "já existe uma transação".
        var again = () => Work.Begin(CancellationToken.None);

        await again.Should().ThrowAsync<NpgsqlException>();
    }

    [Fact]
    public async Task Rollback_AfterAFailedBegin_DoesNothing()
    {
        await Work.Invoking(work => work.Begin(CancellationToken.None)).Should().ThrowAsync<NpgsqlException>();

        var act = () => Work.Rollback(CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task GetOpenConnection_WhenTheDatabaseIsDown_Fails()
    {
        var act = async () => await Session.GetOpenConnection(CancellationToken.None);

        await act.Should().ThrowAsync<NpgsqlException>();
    }

    [Fact]
    public async Task Begin_WithACancelledToken_IsCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => Work.Begin(cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        Session.Transaction.Should().BeNull();
    }

    [Fact]
    public async Task TheScope_CanEndAsynchronouslyAfterAFailure()
    {
        await Work.Invoking(work => work.Begin(CancellationToken.None)).Should().ThrowAsync<NpgsqlException>();

        var act = async () => await _provider.CreateAsyncScope().DisposeAsync();

        await act.Should().NotThrowAsync();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
