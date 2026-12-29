using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Zelafy.Marketplace.Infrastructure;

/// <summary>
/// Uma rotina em segundo plano: a cada intervalo faz uma rodada, num escopo novo (o banco é por escopo). Uma rodada que
/// falha (o banco fora do ar, por exemplo) é registrada e a próxima tenta de novo; a rotina nunca cai por isso.
/// </summary>
internal abstract class PollingWorker(IServiceScopeFactory scopes, TimeSpan interval) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (interval <= TimeSpan.Zero)
        {
            OnDisabled();
            return;
        }

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnce(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // O desligamento do programa: a rotina termina sem alarde.
        }
    }

    /// <summary>Uma rodada. Nenhuma exceção sai daqui, fora o cancelamento de quem chamou.</summary>
    internal async Task RunOnce(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await Round(scope.ServiceProvider, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Uma rodada que falha não pode derrubar a rotina: a próxima tenta de novo.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            OnFailed(exception.GetType().Name);
        }
    }

    protected abstract Task Round(IServiceProvider services, CancellationToken cancellationToken);

    protected abstract void OnDisabled();

    protected abstract void OnFailed(string exceptionType);
}
