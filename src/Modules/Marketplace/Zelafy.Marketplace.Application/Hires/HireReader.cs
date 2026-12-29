using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Marketplace.Application.Hires;

/// <summary>Monta a contratação que o cliente vê, com quem é o profissional. O telefone só é pedido ao Identity depois do pagamento.</summary>
internal sealed class HireReader(
    IHireRepository hires,
    IProposalRepository proposals,
    IUserDirectory directory,
    IUserContacts contacts,
    IPaymentGateway gateway,
    TimeProvider time)
{
    public async Task<HireView> Show(Hire hire, CancellationToken cancellationToken)
    {
        var id = hire.ProfessionalId;
        var proposal = (await proposals.Find(hire.ProposalId, cancellationToken))!;
        var people = await directory.Find([id], cancellationToken);
        var phone = hire.Status == HireStatus.Paid ? await contacts.FindPhone(id, cancellationToken) : null;
        return HireViews.Of(hire, proposal, people.GetValueOrDefault(id), phone, gateway.IsSimulated, time.GetUtcNow());
    }

    /// <summary>A última contratação que interessa ao cliente, ou nulo. Uma à espera cujo prazo passou não interessa mais.</summary>
    public async Task<HireView?> ShowLatest(Guid orderId, CancellationToken cancellationToken)
        => await hires.FindLatest(orderId, cancellationToken) is { } hire
            && (hire.Status != HireStatus.AwaitingPayment || hire.IsPayable(time.GetUtcNow()))
                ? await Show(hire, cancellationToken)
                : null;
}
