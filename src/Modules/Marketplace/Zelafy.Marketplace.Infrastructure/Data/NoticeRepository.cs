using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class NoticeRepository(MarketplaceDb access) : INoticeRepository
{
    public async Task Add(Notice notice, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(notice, cancellationToken);
    }

    public async Task AddForNewOrder(Order order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);

        var today = OrderSchedule.StartOfToday(now);
        await using var db = await access.Open(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO marketplace.notices (id, user_id, kind, order_id, created_at, attempts)
            SELECT gen_random_uuid(), p.user_id, {nameof(NoticeKind.NewOrder)}, {order.Id}, {now}, 0
            FROM marketplace.professional_profiles p
            JOIN marketplace.served_cities c ON c.code = ANY (p.cities) AND c.ibge_code = {order.Address.IbgeCode}
            WHERE p.status = {nameof(VerificationStatus.Approved)}
                AND p.user_id <> {order.ClientId}
                AND {order.ServiceCode} = ANY (p.services)
                AND (
                    SELECT count(*) FROM marketplace.notices n
                    WHERE n.user_id = p.user_id AND n.kind = {nameof(NoticeKind.NewOrder)} AND n.created_at >= {today}
                ) < {Notice.MaxNewOrdersPerDay}
            """,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Notice>> ListDue(DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        // As esperas de Notice.RetryDelayAfter, escritas como limites de data para o banco poder comparar.
        var firstRetryBefore = now - Notice.FirstRetryDelay;
        var laterRetryBefore = now - Notice.LaterRetryDelay;

        await using var db = await access.Open(cancellationToken);
        return await db.Notices.AsNoTracking()
            .Where(notice => notice.SentAt == null
                && notice.GaveUpAt == null
                && (notice.LastAttemptAt == null
                    || (notice.Attempts <= 1 && notice.LastAttemptAt <= firstRetryBefore)
                    || (notice.Attempts > 1 && notice.LastAttemptAt <= laterRetryBefore)))
            .OrderBy(notice => notice.CreatedAt)
            .ThenBy(notice => notice.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryStartAttempt(Notice notice, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notice);

        var id = notice.Id;
        var seen = notice.Attempts;

        // Uma instrução só, que confere e reserva ao mesmo tempo: de dois processos que chegam juntos, o banco deixa um
        // só mudar a linha, e o outro não a encontra mais com o número de tentativas que viu.
        await using var db = await access.Open(cancellationToken);
        var changed = await db.Notices
            .Where(candidate => candidate.Id == id && candidate.Attempts == seen && candidate.SentAt == null && candidate.GaveUpAt == null)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(candidate => candidate.Attempts, seen + 1)
                    .SetProperty(candidate => candidate.LastAttemptAt, now),
                cancellationToken);

        if (changed == 0)
        {
            return false;
        }

        notice.StartAttempt(now);
        return true;
    }

    public async Task MarkSent(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.Notices
            .Where(notice => notice.Id == id && notice.SentAt == null && notice.GaveUpAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(notice => notice.SentAt, now), cancellationToken);
    }

    public async Task GiveUp(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.Notices
            .Where(notice => notice.Id == id && notice.SentAt == null && notice.GaveUpAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(notice => notice.GaveUpAt, now), cancellationToken);
    }
}
