using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Images;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.Orders;

/// <summary>"Meus pedidos": os cancelados por último e, em cada grupo, do mais novo ao mais antigo.</summary>
public sealed record ListOrdersQuery(Guid ClientId) : IQuery<IReadOnlyList<OrderSummaryView>>;

public sealed record GetOrderQuery(Guid ClientId, Guid OrderId) : IQuery<OrderView>;

/// <summary>Uma foto de um pedido da própria pessoa, pela posição (a partir de 1).</summary>
public sealed record GetOrderPhotoQuery(Guid ClientId, Guid OrderId, int Position) : IQuery<OrderPhotoContent>;

/// <summary>A foto aberta para leitura. Quem recebe é dono do fluxo e o descarta.</summary>
public sealed record OrderPhotoContent(Stream Content, string ContentType);

internal sealed class ListOrdersHandler(
    IOrderRepository orders,
    IProposalRepository proposals,
    IHireRepository hires,
    IUserDirectory directory,
    TimeProvider time) : IQueryHandler<ListOrdersQuery, IReadOnlyList<OrderSummaryView>>
{
    /// <summary>Muito além do que uma pessoa pede em anos: é só um teto para a consulta.</summary>
    internal const int Limit = 200;

    public async Task<Result<IReadOnlyList<OrderSummaryView>>> Handle(ListOrdersQuery query, CancellationToken cancellationToken)
    {
        var listed = await orders.List(query.ClientId, Limit, cancellationToken);
        var open = listed.Where(order => order.Status == OrderStatus.Open).Select(order => order.Id).ToList();
        var now = time.GetUtcNow();
        var offered = (await proposals.ListOffered(open, now, cancellationToken)).ToLookup(proposal => proposal.OrderId);

        var active = listed.Where(order => order.Status != OrderStatus.Cancelled).Select(order => order.Id).ToList();
        var current = (await hires.ListCurrent(active, cancellationToken)).ToDictionary(hire => hire.OrderId);
        var people = await directory.Find([.. current.Values.Select(hire => hire.ProfessionalId)], cancellationToken);

        return Result.Success<IReadOnlyList<OrderSummaryView>>(
            [.. listed.Select(order =>
            {
                var hire = current.GetValueOrDefault(order.Id);
                return OrderViews.SummaryOf(
                    order, offered[order.Id].Count(), hire, hire is null ? null : people.GetValueOrDefault(hire.ProfessionalId), now);
            })]);
    }
}

internal sealed class GetOrderHandler(IOrderRepository orders, HireReader reader) : IQueryHandler<GetOrderQuery, OrderView>
{
    public async Task<Result<OrderView>> Handle(GetOrderQuery query, CancellationToken cancellationToken)
        => await orders.Find(query.ClientId, query.OrderId, cancellationToken) is { } order
            ? OrderViews.Of(order, (await orders.ListPhotos(order.Id, cancellationToken)).Count, await reader.ShowLatest(order.Id, cancellationToken))
            : MarketplaceErrors.OrderNotFound;
}

internal sealed class GetOrderPhotoHandler(IOrderRepository orders, IFileStorage storage, ILogger<GetOrderPhotoHandler> logger)
    : IQueryHandler<GetOrderPhotoQuery, OrderPhotoContent>
{
    public async Task<Result<OrderPhotoContent>> Handle(GetOrderPhotoQuery query, CancellationToken cancellationToken)
        => await orders.Find(query.ClientId, query.OrderId, cancellationToken) is { } order
            ? await orders.OpenPhoto(storage, logger, order.Id, query.Position, cancellationToken)
            : MarketplaceErrors.OrderNotFound;
}

internal static class OrderPhotoFiles
{
    /// <summary>A foto do pedido, pela posição. Quem chama já conferiu que a pessoa pode ver o pedido.</summary>
    public static async Task<Result<OrderPhotoContent>> OpenPhoto(
        this IOrderRepository orders,
        IFileStorage storage,
        ILogger logger,
        Guid orderId,
        int position,
        CancellationToken cancellationToken)
    {
        var photo = (await orders.ListPhotos(orderId, cancellationToken)).SingleOrDefault(candidate => candidate.Position == position);
        if (photo is null)
        {
            return MarketplaceErrors.OrderPhotoUnavailable;
        }

        if (await storage.Open(photo.StorageKey, cancellationToken) is not { } content)
        {
            // Como nos documentos: no desenvolvimento a memória se perde a cada partida; em produção é um problema.
            MarketplaceLog.DocumentFileMissing(logger, "order-photo");
            return MarketplaceErrors.OrderPhotoUnavailable;
        }

        return new OrderPhotoContent(content, JpegPhoto.ContentType);
    }
}
