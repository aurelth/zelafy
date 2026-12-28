using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.CancelOrder;

/// <summary>Cancela um pedido da própria pessoa e manda apagar as fotos dele. Repetir devolve o pedido já cancelado.</summary>
public sealed record CancelOrderCommand(Guid ClientId, Guid OrderId) : ICommand<OrderView>;

internal sealed class CancelOrderHandler(IOrderRepository orders, IDiscardedDocumentRepository discards, TimeProvider time)
    : ICommandHandler<CancelOrderCommand, OrderView>
{
    public async Task<Result<OrderView>> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await orders.Lock(command.ClientId, cancellationToken);
        if (await orders.Find(command.ClientId, command.OrderId, cancellationToken) is not { } order)
        {
            return MarketplaceErrors.OrderNotFound;
        }

        var now = time.GetUtcNow();
        if (order.Cancel(now))
        {
            foreach (var photo in await orders.ListPhotos(order.Id, cancellationToken))
            {
                await discards.Add(photo.StorageKey, now, cancellationToken);
            }

            await orders.Cancel(order, cancellationToken);
        }

        return OrderViews.Of(order, photos: 0);
    }
}
