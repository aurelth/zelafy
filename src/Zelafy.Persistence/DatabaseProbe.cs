using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Abre uma conexão do pool e roda um <c>SELECT 1</c>, com prazo. Não usa a conexão do escopo: a checagem
/// não pode depender de uma transação nem atrapalhar uma.
/// </summary>
internal sealed class DatabaseProbe(
    NpgsqlDataSource dataSource,
    IOptions<PostgresOptions> options,
    ILogger<DatabaseProbe> logger) : IDatabaseProbe
{
    public async Task<bool> IsReachable(CancellationToken cancellationToken)
    {
        var timeout = options.Value.ReadinessTimeout;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);

        var ping = Ping(deadline.Token);
        try
        {
            // O driver não atende o cancelamento enquanto espera um servidor que aceitou a conexão e travou:
            // o WaitAsync é o que garante o prazo. A tentativa abandonada acaba sozinha, no prazo do próprio driver.
            await ping.WaitAsync(deadline.Token);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Quem perguntou foi embora: não é o banco que está fora.
            throw;
        }
        catch (OperationCanceledException exception)
        {
            PersistenceLog.NotReady(logger, new TimeoutException($"O banco não respondeu em {timeout}.", exception));
            return false;
        }
#pragma warning disable CA1031 // Qualquer falha significa "não está pronto"; o motivo vai para o log.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            PersistenceLog.NotReady(logger, exception);
            return false;
        }
        finally
        {
            if (!ping.IsCompleted)
            {
                // Se a tentativa abandonada falhar depois, ninguém espera por ela: marca a falha como vista.
                _ = ping.ContinueWith(
                    static task => task.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    private async Task Ping(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);
    }
}
