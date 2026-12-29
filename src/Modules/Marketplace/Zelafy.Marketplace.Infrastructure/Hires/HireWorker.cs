using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.ReconcileHires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Marketplace.Infrastructure.Hires;

/// <summary>
/// A rotina que põe as contratações em dia com o provedor de pagamentos: acha o pagamento que caiu sem ninguém olhando,
/// encerra os que venceram e pede as devoluções. Cada contratação tem a sua transação, e uma que falha não para as outras.
/// </summary>
internal sealed class HireWorker(IServiceScopeFactory scopes, IPaymentGateway gateway, IOptions<HiringOptions> options, ILogger<HireWorker> logger)
    : PollingWorker(scopes, options.Value.PollInterval)
{
    /// <summary>Quantas uma rodada olha: o que passar disso fica para a próxima.</summary>
    internal const int BatchSize = 200;

    private readonly IServiceScopeFactory _scopes = scopes;

    protected override async Task Round(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!gateway.IsAvailable)
        {
            return;
        }

        foreach (var id in await services.GetRequiredService<IHireRepository>().ListUnsettled(BatchSize, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Dispatch(new ReconcileHireCommand(id), cancellationToken);
            }
#pragma warning disable CA1031 // Uma contratação que falha não pode impedir as outras: a próxima rodada tenta de novo.
            catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
            {
                HireLog.HireFailed(logger, exception.GetType().Name);
            }
        }
    }

    protected override void OnDisabled() => HireLog.Disabled(logger);

    protected override void OnFailed(string exceptionType) => HireLog.RoundFailed(logger, exceptionType);
}
