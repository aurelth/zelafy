using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Abre uma conexão do pool e roda um <c>SELECT 1</c>, com prazo. Não usa a conexão do escopo: a checagem
/// não pode depender de uma transação nem atrapalhar uma.
/// </summary>
// Esqueleto do vermelho: a implementação recebe o NpgsqlDataSource, as opções e o ILogger.
internal sealed class DatabaseProbe : IDatabaseProbe
{
    public Task<bool> IsReachable(CancellationToken cancellationToken) => throw new NotImplementedException();
}
