using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class HireRepository(MarketplaceDb access) : IHireRepository
{
    public async Task<Hire?> Find(Guid hireId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Hires.AsNoTracking().SingleOrDefaultAsync(hire => hire.Id == hireId, cancellationToken);
    }

    public async Task<Hire?> FindCurrent(Guid orderId, CancellationToken cancellationToken)
        => (await ListCurrent([orderId], cancellationToken)).SingleOrDefault();

    public async Task<Hire?> FindLatest(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Hires.AsNoTracking()
            .Where(hire => hire.OrderId == orderId && hire.Status != HireStatus.Declined && hire.Status != HireStatus.Expired)
            .OrderByDescending(hire => hire.CreatedAt)
            .ThenBy(hire => hire.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Hire>> ListCurrent(IReadOnlyList<Guid> orderIds, CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0)
        {
            return [];
        }

        await using var db = await access.Open(cancellationToken);
        return await db.Hires.AsNoTracking()
            .Where(hire => orderIds.Contains(hire.OrderId) && (hire.Status == HireStatus.AwaitingPayment || hire.Status == HireStatus.Paid))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<HireOfOrder>> ListJobs(Guid professionalId, int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        var rows = await db.Hires.AsNoTracking()
            .Where(hire => hire.ProfessionalId == professionalId && (hire.Status == HireStatus.Paid || hire.Status == HireStatus.Cancelled))
            .Join(db.Orders.AsNoTracking(), hire => hire.OrderId, order => order.Id, (hire, order) => new { hire, order })
            .OrderBy(row => row.hire.Status == HireStatus.Paid ? 0 : 1)
            .ThenByDescending(row => row.hire.CancelledAt)
            .ThenBy(row => row.hire.Date)
            .ThenBy(row => row.hire.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new HireOfOrder(row.hire, row.order))];
    }

    public async Task<IReadOnlyList<Guid>> ListUnsettled(int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Hires.AsNoTracking()
            .Where(hire => hire.Status == HireStatus.AwaitingPayment || (hire.Status == HireStatus.Cancelled && hire.RefundedAt == null))
            .OrderBy(hire => hire.CreatedAt)
            .Take(limit)
            .Select(hire => hire.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task Add(Hire hire, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(hire, cancellationToken);
    }

    public async Task Update(Hire hire, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            hire,
            cancellationToken,
            nameof(Hire.Status),
            nameof(Hire.PixCode),
            nameof(Hire.PaidAt),
            nameof(Hire.CancelledAt),
            nameof(Hire.CancelledBy),
            nameof(Hire.RefundedAt));
    }

    public async Task UpdateParties(Order order, Proposal proposal, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(order, cancellationToken, nameof(Order.Status));
        await db.SaveChanged(proposal, cancellationToken, nameof(Proposal.Status), nameof(Proposal.WithdrawnAt));
    }
}
