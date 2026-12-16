using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class DiscardedDocumentRepository(MarketplaceDb access) : IDiscardedDocumentRepository
{
    public async Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(new DiscardedDocument(storageKey, now), cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListPending(int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.DiscardedDocuments.AsNoTracking()
            .OrderBy(discarded => discarded.DiscardedAt)
            .ThenBy(discarded => discarded.StorageKey)
            .Select(discarded => discarded.StorageKey)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task Complete(string storageKey, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.DiscardedDocuments.Where(discarded => discarded.StorageKey == storageKey).ExecuteDeleteAsync(cancellationToken);
    }
}
