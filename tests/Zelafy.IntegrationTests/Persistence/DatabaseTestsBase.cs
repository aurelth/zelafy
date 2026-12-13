using Npgsql;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// O que os testes que usam o banco compartilham: um host novo por teste (cada um com o próprio pool e o próprio
/// log) sobre o banco da classe, e os atalhos para abrir um escopo e conferir de fora o que foi gravado.
/// </summary>
public abstract class DatabaseTestsBase(PersistenceDatabase fixture) : IAsyncLifetime
{
    // Interno (e não protected) porque o PersistenceHost é interno e a classe tem de ser pública para o xunit.
    internal PersistenceHost Host { get; private set; } = null!;

    protected TestDatabase Database => fixture.Database;

    public Task InitializeAsync()
    {
        Host = PersistenceHost.For(Database.ConnectionString);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await Host.DisposeAsync();

    protected static (IAtomicWork Work, IDbSession Session) Services(IServiceScope scope)
        => (scope.ServiceProvider.GetRequiredService<IAtomicWork>(), scope.ServiceProvider.GetRequiredService<IDbSession>());

    /// <summary>Roda o corpo dentro de um escopo novo, como uma requisição, e o termina em seguida.</summary>
    protected async Task InScope(Func<IAtomicWork, IDbSession, Task> body)
    {
        await using var scope = Host.CreateScope();
        var (work, session) = Services(scope);
        await body(work, session);
    }

    /// <summary>Quantas linhas de <c>items</c> têm este id, vistas de uma conexão de fora (só o que foi confirmado).</summary>
    protected Task<long> ItemsOutside(Guid id)
        => Database.Scalar<long>("SELECT count(*) FROM items WHERE id = @id", new NpgsqlParameter("id", id));
}
