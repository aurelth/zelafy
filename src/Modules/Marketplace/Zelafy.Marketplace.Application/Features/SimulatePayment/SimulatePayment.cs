using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SimulatePayment;

/// <summary>
/// Só com o provedor de mentira: quem testa decide se o Pix à espera foi pago ou se o prazo dele acabou. Com um provedor de
/// verdade, responde como se a contratação não existisse.
/// </summary>
public sealed record SimulatePaymentCommand(Guid ClientId, Guid OrderId, bool Paid) : ICommand<HireView>;

internal sealed class SimulatePaymentHandler(
    IOrderRepository orders,
    IHireRepository hires,
    HireSettlement settlement,
    HireReader reader,
    IPaymentGateway gateway,
    TimeProvider time) : ICommandHandler<SimulatePaymentCommand, HireView>
{
    public async Task<Result<HireView>> Handle(SimulatePaymentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (gateway is not ISimulatedPayments simulated)
        {
            return MarketplaceErrors.HireNotFound;
        }

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order
            || await hires.FindCurrent(order.Id, cancellationToken) is not { } hire
            || !hire.IsPayable(time.GetUtcNow()))
        {
            return MarketplaceErrors.HireNotFound;
        }

        if (command.Paid)
        {
            simulated.Approve(hire.Id);
            await settlement.Apply(hire, order, await gateway.Find(hire.Id, cancellationToken), cancellationToken);
        }
        else
        {
            await settlement.Close(hire, order, cancellationToken);
        }

        return await reader.Show(hire, cancellationToken);
    }
}
