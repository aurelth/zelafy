using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Notices;

namespace Zelafy.Marketplace.Infrastructure.Notices;

/// <summary>
/// A rotina em segundo plano que manda os avisos por SMS das decisões: a cada <see cref="NoticeDispatchOptions.PollInterval"/>
/// pede ao <see cref="IVerificationNoticeDispatcher"/> que envie o que está na hora. Uma rodada que falha (o banco fora
/// do ar, por exemplo) é registrada e a próxima tenta de novo; a rotina nunca cai por isso.
/// </summary>
internal sealed class VerificationNoticeWorker(
    IServiceScopeFactory scopes,
    IOptions<NoticeDispatchOptions> options,
    ILogger<VerificationNoticeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.PollInterval;
        if (interval <= TimeSpan.Zero)
        {
            NoticeLog.Disabled(logger);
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

    /// <summary>Uma rodada: um escopo novo (o banco é por escopo), uma chamada ao despachante, e nenhuma exceção sai daqui.</summary>
    internal async Task RunOnce(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IVerificationNoticeDispatcher>().DispatchDue(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Uma rodada que falha não pode derrubar a rotina: a próxima tenta de novo.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            NoticeLog.RoundFailed(logger, exception.GetType().Name);
        }
    }
}
