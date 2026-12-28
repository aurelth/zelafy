using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Images;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.Orders;

/// <summary>"Meus pedidos": os abertos primeiro e, em cada grupo, do mais novo ao mais antigo.</summary>
public sealed record ListOrdersQuery(Guid ClientId) : IQuery<IReadOnlyList<OrderSummaryView>>;

public sealed record GetOrderQuery(Guid ClientId, Guid OrderId) : IQuery<OrderView>;

/// <summary>Uma foto de um pedido da própria pessoa, pela posição (a partir de 1).</summary>
public sealed record GetOrderPhotoQuery(Guid ClientId, Guid OrderId, int Position) : IQuery<OrderPhotoContent>;

/// <summary>A foto aberta para leitura. Quem recebe é dono do fluxo e o descarta.</summary>
public sealed record OrderPhotoContent(Stream Content, string ContentType);

internal sealed class ListOrdersHandler(IOrderRepository orders) : IQueryHandler<ListOrdersQuery, IReadOnlyList<OrderSummaryView>>
{
    /// <summary>Muito além do que uma pessoa pede em anos: é só um teto para a consulta.</summary>
    internal const int Limit = 200;

    public async Task<Result<IReadOnlyList<OrderSummaryView>>> Handle(ListOrdersQuery query, CancellationToken cancellationToken)
        => Result.Success<IReadOnlyList<OrderSummaryView>>(
            [.. (await orders.List(query.ClientId, Limit, cancellationToken)).Select(OrderViews.SummaryOf)]);
}

internal sealed class GetOrderHandler(IOrderRepository orders) : IQueryHandler<GetOrderQuery, OrderView>
{
    public async Task<Result<OrderView>> Handle(GetOrderQuery query, CancellationToken cancellationToken)
        => await orders.Find(query.ClientId, query.OrderId, cancellationToken) is { } order
            ? OrderViews.Of(order, (await orders.ListPhotos(order.Id, cancellationToken)).Count)
            : MarketplaceErrors.OrderNotFound;
}

internal sealed class GetOrderPhotoHandler(IOrderRepository orders, IFileStorage storage, ILogger<GetOrderPhotoHandler> logger)
    : IQueryHandler<GetOrderPhotoQuery, OrderPhotoContent>
{
    public async Task<Result<OrderPhotoContent>> Handle(GetOrderPhotoQuery query, CancellationToken cancellationToken)
    {
        if (await orders.Find(query.ClientId, query.OrderId, cancellationToken) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        var photo = (await orders.ListPhotos(order.Id, cancellationToken)).SingleOrDefault(candidate => candidate.Position == query.Position);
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
