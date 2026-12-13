using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data;

internal sealed class LoginChallengeRepository(IdentityDb access) : ILoginChallengeRepository
{
    public async Task<LoginChallenge?> FindLatest(PhoneNumber phone, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // Trava o celular até o fim da transação: pedidos e tentativas simultâneas do mesmo número passam um de
        // cada vez. Sem isto, cinquenta tentativas ao mesmo tempo leriam "0 tentativas" e todas passariam do limite.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({phone.E164}, 0))", cancellationToken);

        var latest = await db.LoginChallenges
            .FromSql($"SELECT * FROM identity.login_challenges WHERE phone = {phone.E164} ORDER BY created_at DESC LIMIT 1")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return latest.SingleOrDefault();
    }

    public async Task<IReadOnlyList<DateTimeOffset>> CreatedSince(
        PhoneNumber phone,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        return await db.LoginChallenges
            .AsNoTracking()
            .Where(challenge => challenge.Phone == phone && challenge.CreatedAt > since)
            .OrderBy(challenge => challenge.CreatedAt)
            .Select(challenge => challenge.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task Add(LoginChallenge challenge, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(challenge, cancellationToken);
    }

    public async Task Update(LoginChallenge challenge, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            challenge,
            cancellationToken,
            nameof(LoginChallenge.FailedAttempts),
            nameof(LoginChallenge.ConsumedAt),
            nameof(LoginChallenge.LockedUntil));
    }
}
