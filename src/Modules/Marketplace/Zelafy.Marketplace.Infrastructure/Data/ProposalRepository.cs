using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class ProposalRepository(MarketplaceDb access) : IProposalRepository
{
    public async Task<Order?> FindOrder(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Orders.AsNoTracking().SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);
    }

    public async Task<IReadOnlyList<OpenOrder>> ListOpenOrders(
        Guid professionalId,
        IReadOnlyList<string> services,
        IReadOnlyList<int> cities,
        DateTimeOffset now,
        int limit,
        CancellationToken cancellationToken)
    {
        // A regra de Order.TakesProposals, escrita para o banco.
        var today = OrderSchedule.TodayAt(now);
        var oldest = Order.OldestTakingProposals(now);

        await using var db = await access.Open(cancellationToken);
        var rows = await db.Orders.AsNoTracking()
            .Where(order => order.Status == OrderStatus.Open
                && order.ClientId != professionalId
                && services.Contains(order.ServiceCode)
                && cities.Contains(order.Address.IbgeCode)
                && (order.Schedule.Date != null ? order.Schedule.Date >= today : order.CreatedAt >= oldest)
                && !db.Proposals.Any(proposal => proposal.OrderId == order.Id
                    && proposal.ProfessionalId == professionalId
                    && proposal.Status == ProposalStatus.Sent))
            .OrderByDescending(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .Take(limit)
            .Select(order => new { Order = order, Photos = db.OrderPhotos.Count(photo => photo.OrderId == order.Id) })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new OpenOrder(row.Order, row.Photos))];
    }

    public async Task<Proposal?> Find(Guid proposalId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Proposals.AsNoTracking().SingleOrDefaultAsync(proposal => proposal.Id == proposalId, cancellationToken);
    }

    public async Task<Proposal?> FindSent(Guid orderId, Guid professionalId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Proposals.AsNoTracking().SingleOrDefaultAsync(
            proposal => proposal.OrderId == orderId && proposal.ProfessionalId == professionalId && proposal.Status == ProposalStatus.Sent,
            cancellationToken);
    }

    public async Task<Proposal?> FindHired(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Proposals.AsNoTracking()
            .SingleOrDefaultAsync(proposal => proposal.OrderId == orderId && proposal.Status == ProposalStatus.Hired, cancellationToken);
    }

    public async Task<bool> HadAny(Guid orderId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Proposals.AnyAsync(proposal => proposal.OrderId == orderId, cancellationToken);
    }

    public async Task<IReadOnlyList<ProposalOfOrder>> ListSent(Guid professionalId, int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        var rows = await db.Proposals.AsNoTracking()
            .Where(proposal => proposal.ProfessionalId == professionalId && proposal.Status == ProposalStatus.Sent)
            .OrderByDescending(proposal => proposal.CreatedAt)
            .ThenBy(proposal => proposal.Id)
            .Take(limit)
            .Join(db.Orders.AsNoTracking(), proposal => proposal.OrderId, order => order.Id, (proposal, order) => new { proposal, order })
            .ToListAsync(cancellationToken);

        // O banco não promete manter a ordem depois da junção.
        return [.. rows
            .OrderByDescending(row => row.proposal.CreatedAt)
            .ThenBy(row => row.proposal.Id)
            .Select(row => new ProposalOfOrder(row.proposal, row.order))];
    }

    public async Task<IReadOnlyList<Proposal>> ListOffered(IReadOnlyList<Guid> orderIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0)
        {
            return [];
        }

        // A regra de Proposal.IsOffered, escrita para o banco.
        var today = OrderSchedule.TodayAt(now);
        await using var db = await access.Open(cancellationToken);
        return await db.Proposals.AsNoTracking()
            .Where(proposal => orderIds.Contains(proposal.OrderId) && proposal.Status == ProposalStatus.Sent && proposal.Date >= today)
            .OrderBy(proposal => proposal.CreatedAt)
            .ThenBy(proposal => proposal.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task Add(Proposal proposal, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(proposal, cancellationToken);
    }

    public async Task Withdraw(Proposal proposal, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(proposal, cancellationToken, nameof(Proposal.Status), nameof(Proposal.WithdrawnAt));
    }
}
