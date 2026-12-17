using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class VerificationNoticeRepository(MarketplaceDb access) : IVerificationNoticeRepository
{
    public async Task Add(VerificationNotice notice, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(notice, cancellationToken);
    }

    public async Task<IReadOnlyList<VerificationNotice>> ListDue(DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        // As esperas de VerificationNotice.RetryDelayAfter, escritas como limites de data para o banco poder comparar.
        var firstRetryBefore = now - VerificationNotice.FirstRetryDelay;
        var laterRetryBefore = now - VerificationNotice.LaterRetryDelay;

        await using var db = await access.Open(cancellationToken);
        return await db.VerificationNotices.AsNoTracking()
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

    public async Task<bool> TryStartAttempt(VerificationNotice notice, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notice);

        var id = notice.Id;
        var seen = notice.Attempts;

        // Uma instrução só, que confere e reserva ao mesmo tempo: de dois processos que chegam juntos, o banco deixa um
        // só mudar a linha, e o outro não a encontra mais com o número de tentativas que viu.
        await using var db = await access.Open(cancellationToken);
        var changed = await db.VerificationNotices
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
        await db.VerificationNotices
            .Where(notice => notice.Id == id && notice.SentAt == null && notice.GaveUpAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(notice => notice.SentAt, now), cancellationToken);
    }

    public async Task GiveUp(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.VerificationNotices
            .Where(notice => notice.Id == id && notice.SentAt == null && notice.GaveUpAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(notice => notice.GaveUpAt, now), cancellationToken);
    }
}
