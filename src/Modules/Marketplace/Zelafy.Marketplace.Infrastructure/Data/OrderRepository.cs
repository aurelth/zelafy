using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class OrderRepository(MarketplaceDb access) : IOrderRepository
{
    public async Task Lock(Guid clientId, CancellationToken cancellationToken)
    {
        var name = $"marketplace.orders:{clientId:N}";
        await using var db = await access.Open(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({name}, 0))", cancellationToken);
    }

    public async Task<Order?> Find(Guid clientId, Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(order => order.Id == orderId && order.ClientId == clientId, cancellationToken);
    }

    public async Task<bool> Exists(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Orders.AnyAsync(order => order.Id == orderId, cancellationToken);
    }

    public async Task<int> CountOpen(Guid clientId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Orders.CountAsync(order => order.ClientId == clientId && order.Status == OrderStatus.Open, cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> List(Guid clientId, int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Orders.AsNoTracking()
            .Where(order => order.ClientId == clientId)
            .OrderBy(order => order.Status == OrderStatus.Cancelled ? 1 : 0)
            .ThenByDescending(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrderPhoto>> ListPhotos(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.OrderPhotos.AsNoTracking()
            .Where(photo => photo.OrderId == orderId)
            .OrderBy(photo => photo.Position)
            .ToListAsync(cancellationToken);
    }

    public async Task Add(Order order, IReadOnlyList<OrderPhoto> photos, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        db.Add(order);
        db.AddRange(photos);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task Cancel(Order order, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);

        await using var db = await access.Open(cancellationToken);
        await db.OrderPhotos.Where(photo => photo.OrderId == order.Id).ExecuteDeleteAsync(cancellationToken);
        await db.SaveChanged(order, cancellationToken, nameof(Order.Status), nameof(Order.CancelledAt));
    }
}
