using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.CancelOrder;

/// <summary>
/// Cancela um pedido da própria pessoa e manda apagar as fotos dele. Repetir devolve o pedido já cancelado. Um pagamento à
/// espera é encerrado antes; o pedido que já tem um profissional contratado não se cancela por aqui.
/// </summary>
public sealed record CancelOrderCommand(Guid ClientId, Guid OrderId) : ICommand<OrderView>;

internal sealed class CancelOrderHandler(
    IOrderRepository orders,
    IHireRepository hires,
    HireSettlement settlement,
    HireReader reader,
    IDiscardedDocumentRepository discards,
    TimeProvider time) : ICommandHandler<CancelOrderCommand, OrderView>
{
    public async Task<Result<OrderView>> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        if (order.Status == OrderStatus.Hired)
        {
            return MarketplaceErrors.OrderHired;
        }

        if (await hires.FindCurrent(order.Id, cancellationToken) is { } paying && !await settlement.Close(paying, order, cancellationToken))
        {
            // Foi pago neste instante: a contratação vale, e a tela mostra isso.
            var photos = await orders.ListPhotos(order.Id, cancellationToken);
            return OrderViews.Of(order, photos.Count, await reader.Show(paying, cancellationToken));
        }

        await orders.CancelWithPhotos(order, discards, time.GetUtcNow(), cancellationToken);
        return OrderViews.Of(order, photos: 0, await reader.ShowLatest(order.Id, cancellationToken));
    }
}

internal static class OrderCancellation
{
    /// <summary>Cancela o pedido e manda apagar as fotos. Não faz nada num que já estava cancelado.</summary>
    public static async Task CancelWithPhotos(
        this IOrderRepository orders,
        Order order,
        IDiscardedDocumentRepository discards,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!order.Cancel(now))
        {
            return;
        }

        foreach (var photo in await orders.ListPhotos(order.Id, cancellationToken))
        {
            await discards.Add(photo.StorageKey, now, cancellationToken);
        }

        await orders.Cancel(order, cancellationToken);
    }
}
