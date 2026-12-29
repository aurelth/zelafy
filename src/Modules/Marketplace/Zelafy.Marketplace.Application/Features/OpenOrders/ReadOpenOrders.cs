using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.OpenOrders;

/// <summary>O painel do profissional: os pedidos novos dos serviços e das cidades dele, do mais novo ao mais antigo.</summary>
public sealed record ListOpenOrdersQuery(Guid ProfessionalId) : IQuery<IReadOnlyList<OpenOrderView>>;

/// <summary>Um pedido que o profissional pode orçar, ou em que já tem proposta enviada.</summary>
public sealed record GetOpenOrderQuery(Guid ProfessionalId, Guid OrderId) : IQuery<OpenOrderDetailView>;

/// <summary>Uma foto desse pedido, pela posição (a partir de 1).</summary>
public sealed record GetOpenOrderPhotoQuery(Guid ProfessionalId, Guid OrderId, int Position) : IQuery<OrderPhotoContent>;

/// <summary>As propostas que o profissional enviou e não retirou, da mais nova à mais antiga.</summary>
public sealed record ListSentProposalsQuery(Guid ProfessionalId) : IQuery<IReadOnlyList<SentProposalView>>;

/// <summary>O que o profissional pode ver de um pedido: o mesmo para a página e para as fotos.</summary>
internal sealed class OpenOrderAccess(IProposalRepository proposals, IProfessionalProfileRepository profiles, ICatalogRepository catalog)
{
    /// <summary>
    /// O pedido e a proposta enviada, se há. Com proposta, o pedido continua à vista mesmo cancelado ou fora do alcance; sem
    /// ela, só o que ele alcança e ainda recebe propostas.
    /// </summary>
    public async Task<Result<(Order Order, Proposal? Sent)>> Find(Guid professionalId, Guid orderId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var reach = await profiles.ReachOf(catalog, professionalId, cancellationToken);
        if (reach.IsFailure)
        {
            return Result.Failure<(Order, Proposal?)>(reach.Error);
        }

        if (await proposals.FindOrder(orderId, cancellationToken) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        if (await proposals.FindSent(orderId, professionalId, cancellationToken) is { } sent)
        {
            return (order, sent);
        }

        if (!reach.Value.Covers(order))
        {
            return MarketplaceErrors.OrderNotFound;
        }

        return order.TakesProposals(now) ? (order, null) : MarketplaceErrors.OrderClosedToProposals;
    }
}

internal sealed class ListOpenOrdersHandler(
    IProposalRepository proposals,
    IProfessionalProfileRepository profiles,
    ICatalogRepository catalog,
    TimeProvider time) : IQueryHandler<ListOpenOrdersQuery, IReadOnlyList<OpenOrderView>>
{
    /// <summary>O mais que o painel mostra de uma vez: orçados os primeiros, a lista anda.</summary>
    internal const int Limit = 100;

    public async Task<Result<IReadOnlyList<OpenOrderView>>> Handle(ListOpenOrdersQuery query, CancellationToken cancellationToken)
    {
        var found = await profiles.ReachOf(catalog, query.ProfessionalId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<IReadOnlyList<OpenOrderView>>(found.Error);
        }

        var reach = found.Value;
        var open = await proposals.ListOpenOrders(
            reach.ProfessionalId, reach.Services, reach.Cities, time.GetUtcNow(), Limit, cancellationToken);
        return Result.Success<IReadOnlyList<OpenOrderView>>([.. open.Select(row => ProposalViews.Of(row.Order, row.Photos))]);
    }
}

internal sealed class GetOpenOrderHandler(
    IProposalRepository proposals,
    IOrderRepository orders,
    IProfessionalProfileRepository profiles,
    ICatalogRepository catalog,
    IUserDirectory directory,
    IOptions<HiringOptions> options,
    TimeProvider time) : IQueryHandler<GetOpenOrderQuery, OpenOrderDetailView>
{
    public async Task<Result<OpenOrderDetailView>> Handle(GetOpenOrderQuery query, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var found = await new OpenOrderAccess(proposals, profiles, catalog).Find(query.ProfessionalId, query.OrderId, now, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<OpenOrderDetailView>(found.Error);
        }

        var (order, sent) = found.Value;
        var people = await directory.Find([order.ClientId], cancellationToken);
        var photos = await orders.ListPhotos(order.Id, cancellationToken);
        return ProposalViews.DetailOf(
            order,
            people.GetValueOrDefault(order.ClientId)?.ShortName ?? ProposalViews.UnknownClient,
            photos.Count,
            sent,
            options.Value.FeeBasisPoints,
            now);
    }
}

internal sealed class GetOpenOrderPhotoHandler(
    IProposalRepository proposals,
    IOrderRepository orders,
    IProfessionalProfileRepository profiles,
    ICatalogRepository catalog,
    IFileStorage storage,
    TimeProvider time,
    ILogger<GetOpenOrderPhotoHandler> logger) : IQueryHandler<GetOpenOrderPhotoQuery, OrderPhotoContent>
{
    public async Task<Result<OrderPhotoContent>> Handle(GetOpenOrderPhotoQuery query, CancellationToken cancellationToken)
    {
        var found = await new OpenOrderAccess(proposals, profiles, catalog)
            .Find(query.ProfessionalId, query.OrderId, time.GetUtcNow(), cancellationToken);
        return found.IsSuccess
            ? await orders.OpenPhoto(storage, logger, query.OrderId, query.Position, cancellationToken)
            : Result.Failure<OrderPhotoContent>(found.Error);
    }
}

internal sealed class ListSentProposalsHandler(IProposalRepository proposals, TimeProvider time)
    : IQueryHandler<ListSentProposalsQuery, IReadOnlyList<SentProposalView>>
{
    internal const int Limit = 200;

    public async Task<Result<IReadOnlyList<SentProposalView>>> Handle(ListSentProposalsQuery query, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var sent = await proposals.ListSent(query.ProfessionalId, Limit, cancellationToken);
        return Result.Success<IReadOnlyList<SentProposalView>>([.. sent.Select(row => ProposalViews.SentOf(row, now))]);
    }
}
