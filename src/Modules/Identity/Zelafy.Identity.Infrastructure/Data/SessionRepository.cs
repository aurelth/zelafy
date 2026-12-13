using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data;

internal sealed class SessionRepository(IdentityDb access) : ISessionRepository
{
    public async Task<UserSession?> FindByTokenHash(string tokenHash, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // Trava a linha até o fim da transação: duas trocas do mesmo token ao mesmo tempo passam uma de cada vez, e a
        // segunda já o encontra trocado (reuso). Sem isto, as duas veriam o token ativo e abririam duas sessões.
        var found = await db.Sessions
            .FromSql($"SELECT * FROM identity.user_sessions WHERE token_hash = {tokenHash} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return found.SingleOrDefault();
    }

    public async Task Add(UserSession session, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(session, cancellationToken);
    }

    public async Task Update(UserSession session, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(session, cancellationToken, nameof(UserSession.RotatedAt), nameof(UserSession.RevokedAt));
    }

    public async Task RevokeFamily(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        await db.Sessions
            .Where(session => session.FamilyId == familyId && session.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedAt, now), cancellationToken);
    }
}
