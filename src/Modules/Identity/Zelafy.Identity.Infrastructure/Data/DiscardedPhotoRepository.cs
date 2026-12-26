using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Application.Abstractions;

namespace Zelafy.Identity.Infrastructure.Data;

internal sealed class DiscardedPhotoRepository(IdentityDb access) : IDiscardedPhotoRepository
{
    public async Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(new DiscardedPhoto(storageKey, now), cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListPending(int limit, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.DiscardedPhotos.AsNoTracking()
            .OrderBy(photo => photo.DiscardedAt)
            .ThenBy(photo => photo.StorageKey)
            .Select(photo => photo.StorageKey)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task Complete(string storageKey, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.DiscardedPhotos.Where(photo => photo.StorageKey == storageKey).ExecuteDeleteAsync(cancellationToken);
    }
}
