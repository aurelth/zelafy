using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class WaitingListRepository(MarketplaceDb access) : IWaitingListRepository
{
    public async Task<bool> Contains(Guid userId, int ibgeCode, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.WaitingList.AnyAsync(entry => entry.UserId == userId && entry.IbgeCode == ibgeCode, cancellationToken);
    }

    public async Task Add(WaitingListEntry entry, CancellationToken cancellationToken)
    {
        // Dois toques seguidos no botão chegam ao mesmo tempo: quem decide que é uma linha só é o banco.
        await using var db = await access.Open(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO marketplace.waiting_list (user_id, ibge_code, created_at)
            VALUES ({entry.UserId}, {entry.IbgeCode}, {entry.CreatedAt})
            ON CONFLICT (user_id, ibge_code) DO NOTHING
            """,
            cancellationToken);
    }
}
