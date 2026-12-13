using System.Data.Common;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Uma conexão e uma transação PostgreSQL por escopo, compartilhadas por todos os módulos. Um escopo é uma
/// requisição ou um job e usa a instância em sequência, nunca em paralelo.
/// </summary>
// Esqueleto do vermelho: nada é implementado ainda. A implementação recebe o NpgsqlDataSource e o ILogger.
internal sealed class AtomicWork : IAtomicWork, IDbSession, IAsyncDisposable, IDisposable
{
    public DbTransaction? Transaction => throw new NotImplementedException();

    public ValueTask<DbConnection> GetOpenConnection(CancellationToken cancellationToken)
        => throw new NotImplementedException();

    public Task Begin(CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task Commit(CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task Rollback(CancellationToken cancellationToken) => throw new NotImplementedException();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public void Dispose()
    {
    }
}
