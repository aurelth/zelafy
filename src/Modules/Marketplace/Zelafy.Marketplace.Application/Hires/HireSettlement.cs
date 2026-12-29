using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Marketplace.Application.Hires;

/// <summary>
/// O que acontece com uma contratação à espera quando o provedor diz como ficou o pagamento. Quem chama já tem a trava dos
/// pedidos do cliente (<see cref="IOrderRepository.Lock"/>) e leu tudo depois dela.
/// </summary>
internal sealed class HireSettlement(
    IPaymentGateway gateway,
    IHireRepository hires,
    IProposalRepository proposals,
    INoticeRepository notices,
    TimeProvider time,
    ILogger<HireSettlement> logger)
{
    /// <summary>Aplica o estado que o provedor informou. Um Pix ainda não pago guarda o código.</summary>
    public async Task Apply(Hire hire, Order order, PaymentState state, CancellationToken cancellationToken)
    {
        switch (state.Status)
        {
            case PaymentStatus.Approved:
                await Pay(hire, order, cancellationToken);
                return;
            case PaymentStatus.Declined:
                hire.Decline();
                MarketplaceLog.PaymentDeclined(logger, hire.Method.ToString());
                break;
            case PaymentStatus.Cancelled:
                hire.Expire();
                break;
            default:
                if (state.PixCode is { } code)
                {
                    hire.WaitForPix(code);
                }

                break;
        }

        await hires.Update(hire, cancellationToken);
    }

    /// <summary>
    /// Encerra uma contratação à espera. O provedor é avisado antes, para ninguém pagar uma contratação que não vale mais;
    /// se ele responde que já foi paga, ela vale. Devolve se ela foi encerrada.
    /// </summary>
    public async Task<bool> Close(Hire hire, Order order, CancellationToken cancellationToken)
    {
        var state = await gateway.Cancel(hire.Id, cancellationToken);
        if (state.Status == PaymentStatus.Pending)
        {
            throw new InvalidOperationException("O provedor não cancelou a cobrança: ela ainda pode ser paga.");
        }

        await Apply(hire, order, state, cancellationToken);
        return hire.Status != HireStatus.Paid;
    }

    private async Task Pay(Hire hire, Order order, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var proposal = (await proposals.Find(hire.ProposalId, cancellationToken))!;
        hire.Pay(now);
        order.Hire();
        proposal.Hire();

        await hires.Update(hire, cancellationToken);
        await hires.UpdateParties(order, proposal, cancellationToken);
        await notices.Add(Notice.ForOrder(hire.ProfessionalId, NoticeKind.Hired, order.Id, now), cancellationToken);
        MarketplaceLog.HirePaid(logger, hire.Method.ToString());
    }
}
