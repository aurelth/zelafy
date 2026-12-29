using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.Checkout;

/// <summary>O que a pessoa confere antes de pagar por uma proposta de um pedido aberto dela.</summary>
public sealed record GetCheckoutQuery(Guid ClientId, Guid OrderId, Guid ProposalId) : IQuery<CheckoutView>;

internal sealed class GetCheckoutHandler(
    IOrderRepository orders,
    IProposalRepository proposals,
    IUserDirectory directory,
    IPaymentGateway gateway,
    IOptions<HiringOptions> options,
    TimeProvider time) : IQueryHandler<GetCheckoutQuery, CheckoutView>
{
    public async Task<Result<CheckoutView>> Handle(GetCheckoutQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var now = time.GetUtcNow();
        if (await orders.Find(query.ClientId, query.OrderId, cancellationToken) is not { Status: OrderStatus.Open } order
            || (await proposals.ListOffered([order.Id], now, cancellationToken)).SingleOrDefault(offer => offer.Id == query.ProposalId) is not { } proposal)
        {
            return MarketplaceErrors.ProposalNotFound;
        }

        var people = await directory.Find([proposal.ProfessionalId], cancellationToken);
        var until = Hire.LastFreeCancellation(proposal.Date, proposal.Period);
        return new CheckoutView(
            ProposalViews.OfferOf(proposal, people.GetValueOrDefault(proposal.ProfessionalId)),
            OrderViews.ServiceOf(order),
            OrderViews.AddressOf(order),
            until > now ? until : null,
            gateway.IsAvailable && options.Value.FeeBasisPoints is not null,
            gateway.IsSimulated);
    }
}
