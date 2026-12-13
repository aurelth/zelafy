using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Antes de o processo aceitar pedidos, leva o schema de cada módulo à versão do código, na ordem em que os módulos
/// foram registrados. Se uma migration falhar, o processo não sobe: servir pedidos com o schema velho é pior do que
/// não servir. Vários processos subindo juntos se acertam sozinhos, porque o EF Core trava o banco enquanto migra.
/// </summary>
internal sealed class MigrationRunner(
    IEnumerable<IModuleMigrator> migrators,
    IOptions<PostgresOptions> options,
    ILogger<MigrationRunner> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.MigrateOnStart)
        {
            return;
        }

        foreach (var migrator in migrators)
        {
            PersistenceLog.MigrationStarted(logger, migrator.Module);
            var clock = Stopwatch.StartNew();

            try
            {
                await migrator.Migrate(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                PersistenceLog.MigrationFailed(logger, exception, migrator.Module);
                throw;
            }

            PersistenceLog.MigrationFinished(logger, migrator.Module, clock.ElapsedMilliseconds);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
