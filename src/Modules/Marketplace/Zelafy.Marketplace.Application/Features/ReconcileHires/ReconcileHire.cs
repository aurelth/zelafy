using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ReconcileHires;

/// <summary>
/// Põe uma contratação em dia com o provedor: a que espera é paga, recusada ou, passado o prazo, encerrada; a desfeita tem a
/// devolução pedida até o provedor aceitar. Não faz nada numa que já está em dia.
/// </summary>
public sealed record ReconcileHireCommand(Guid HireId) : ICommand;

internal sealed class ReconcileHireHandler(
    IOrderRepository orders,
    IProposalRepository proposals,
    IHireRepository hires,
    HireSettlement settlement,
    IPaymentGateway gateway,
    TimeProvider time,
    ILogger<ReconcileHireHandler> logger) : ICommandHandler<ReconcileHireCommand>
{
    public async Task<Result> Handle(ReconcileHireCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await hires.Find(command.HireId, cancellationToken) is not { } seen
            || await proposals.FindOrder(seen.OrderId, cancellationToken) is not { } known)
        {
            return Result.Failure(MarketplaceErrors.HireNotFound);
        }

        await orders.Lock(known.ClientId, cancellationToken);
        var hire = (await hires.Find(command.HireId, cancellationToken))!;
        var now = time.GetUtcNow();
        if (hire.Status == HireStatus.AwaitingPayment)
        {
            var order = (await proposals.FindOrder(hire.OrderId, cancellationToken))!;
            if (!hire.IsPayable(now))
            {
                await settlement.Close(hire, order, cancellationToken);
            }
            else if (await gateway.Find(hire.Id, cancellationToken) is { Status: PaymentStatus.Approved or PaymentStatus.Declined } state)
            {
                // Dentro do prazo, "não existe" pode ser só a cobrança que ainda não foi feita: espera-se o prazo.
                await settlement.Apply(hire, order, state, cancellationToken);
            }
        }
        else if (hire.NeedsRefund)
        {
            if (await gateway.Refund(hire.Id, cancellationToken))
            {
                hire.MarkRefunded(now);
                await hires.Update(hire, cancellationToken);
                MarketplaceLog.HireRefunded(logger);
            }
            else
            {
                MarketplaceLog.RefundNotAccepted(logger);
            }
        }

        return Result.Success();
    }
}
