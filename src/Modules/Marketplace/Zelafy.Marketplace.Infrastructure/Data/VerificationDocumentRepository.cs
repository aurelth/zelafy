using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class VerificationDocumentRepository(MarketplaceDb access) : IVerificationDocumentRepository
{
    public async Task<IReadOnlyList<VerificationDocument>> List(Guid userId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.VerificationDocuments.AsNoTracking().Where(document => document.UserId == userId).ToListAsync(cancellationToken);
    }

    public async Task<VerificationDocument?> Find(Guid userId, string type, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.VerificationDocuments.AsNoTracking()
            .SingleOrDefaultAsync(document => document.UserId == userId && document.Type == type, cancellationToken);
    }

    public async Task Add(VerificationDocument document, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(document, cancellationToken);
    }

    public async Task Update(VerificationDocument document, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            document,
            cancellationToken,
            nameof(VerificationDocument.StorageKey),
            nameof(VerificationDocument.ContentType),
            nameof(VerificationDocument.SizeBytes),
            nameof(VerificationDocument.FileName),
            nameof(VerificationDocument.UploadedAt));
    }

    public async Task Remove(Guid userId, string type, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.VerificationDocuments
            .Where(document => document.UserId == userId && document.Type == type)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
