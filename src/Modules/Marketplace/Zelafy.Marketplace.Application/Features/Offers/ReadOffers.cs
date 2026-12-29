using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.Offers;

/// <summary>As propostas de um pedido da própria pessoa, para ela comparar. Um pedido cancelado não tem nenhuma.</summary>
public sealed record ListOffersQuery(Guid ClientId, Guid OrderId) : IQuery<IReadOnlyList<OfferView>>;

/// <summary>Uma dessas propostas, com o perfil de quem a enviou.</summary>
public sealed record GetOfferQuery(Guid ClientId, Guid OrderId, Guid ProposalId) : IQuery<OfferProfileView>;

/// <summary>De quem é a proposta: o que a rota da foto de perfil precisa saber. Não chega à tela.</summary>
public sealed record FindOfferProfessionalQuery(Guid ClientId, Guid OrderId, Guid ProposalId) : IQuery<Guid>;

internal static class ClientOffers
{
    /// <summary>
    /// As propostas que o cliente vê nesse pedido, ou nulo se o pedido não é dele. Depois de contratar, só a contratada: é
    /// como ele continua vendo o perfil do profissional.
    /// </summary>
    public static async Task<IReadOnlyList<Proposal>?> OffersOf(
        this IProposalRepository proposals,
        IOrderRepository orders,
        Guid clientId,
        Guid orderId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
        => await orders.Find(clientId, orderId, cancellationToken) switch
        {
            null => null,
            { Status: OrderStatus.Open } => await proposals.ListOffered([orderId], now, cancellationToken),
            { Status: OrderStatus.Hired } => await proposals.FindHired(orderId, cancellationToken) is { } hired ? [hired] : [],
            _ => [],
        };
}

internal sealed class ListOffersHandler(IProposalRepository proposals, IOrderRepository orders, IUserDirectory directory, TimeProvider time)
    : IQueryHandler<ListOffersQuery, IReadOnlyList<OfferView>>
{
    public async Task<Result<IReadOnlyList<OfferView>>> Handle(ListOffersQuery query, CancellationToken cancellationToken)
    {
        if (await proposals.OffersOf(orders, query.ClientId, query.OrderId, time.GetUtcNow(), cancellationToken) is not { } offers)
        {
            return Result.Failure<IReadOnlyList<OfferView>>(MarketplaceErrors.OrderNotFound);
        }

        var people = await directory.Find([.. offers.Select(offer => offer.ProfessionalId)], cancellationToken);
        return Result.Success<IReadOnlyList<OfferView>>(
            [.. offers.Select(offer => ProposalViews.OfferOf(offer, people.GetValueOrDefault(offer.ProfessionalId)))]);
    }
}

internal sealed class GetOfferHandler(
    IProposalRepository proposals,
    IOrderRepository orders,
    IProfessionalProfileRepository profiles,
    ICatalogRepository catalog,
    IUserDirectory directory,
    TimeProvider time) : IQueryHandler<GetOfferQuery, OfferProfileView>
{
    public async Task<Result<OfferProfileView>> Handle(GetOfferQuery query, CancellationToken cancellationToken)
    {
        var offers = await proposals.OffersOf(orders, query.ClientId, query.OrderId, time.GetUtcNow(), cancellationToken);
        if (offers?.SingleOrDefault(offer => offer.Id == query.ProposalId) is not { } proposal
            || await profiles.Find(proposal.ProfessionalId, cancellationToken) is not { } profile)
        {
            return MarketplaceErrors.ProposalNotFound;
        }

        var people = await directory.Find([proposal.ProfessionalId], cancellationToken);
        var shown = ProfessionalProfileViews.Of(profile, [], await catalog.LoadProfileOptions(cancellationToken));
        return new OfferProfileView(
            ProposalViews.OfferOf(proposal, people.GetValueOrDefault(proposal.ProfessionalId)),
            shown.About,
            shown.Services,
            shown.Cities,
            proposal.Status == ProposalStatus.Hired);
    }
}

internal sealed class FindOfferProfessionalHandler(IProposalRepository proposals, IOrderRepository orders, TimeProvider time)
    : IQueryHandler<FindOfferProfessionalQuery, Guid>
{
    public async Task<Result<Guid>> Handle(FindOfferProfessionalQuery query, CancellationToken cancellationToken)
    {
        var offers = await proposals.OffersOf(orders, query.ClientId, query.OrderId, time.GetUtcNow(), cancellationToken);
        return offers?.SingleOrDefault(offer => offer.Id == query.ProposalId) is { } proposal
            ? proposal.ProfessionalId
            : MarketplaceErrors.ProposalNotFound;
    }
}
