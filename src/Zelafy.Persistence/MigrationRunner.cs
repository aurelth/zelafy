using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Antes de o processo aceitar pedidos, leva o schema de cada módulo à versão do código, na ordem em que os módulos
/// foram registrados. Se uma migration falhar, o processo não sobe: servir pedidos com o schema velho é pior do que
/// não servir. Vários processos subindo juntos se acertam sozinhos: cada um espera a trava de migração do banco
/// (<see cref="IMigrationLock"/>) e só migra quando o anterior terminou.
/// </summary>
internal sealed class MigrationRunner(
    IEnumerable<IModuleMigrator> migrators,
    IMigrationLock migrationLock,
    IOptions<PostgresOptions> options,
    ILogger<MigrationRunner> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.MigrateOnStart)
        {
            return;
        }

        await using var held = await AcquireLock(cancellationToken);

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

    private async Task<IAsyncDisposable> AcquireLock(CancellationToken cancellationToken)
    {
        try
        {
            return await migrationLock.Acquire(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            PersistenceLog.MigrationLockFailed(logger, exception);
            throw;
        }
    }
}
