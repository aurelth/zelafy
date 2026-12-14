using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data;

internal sealed class LoginChallengeRepository(IdentityDb access) : ILoginChallengeRepository
{
    // A trava global do envio de SMS usa a forma de duas chaves do PostgreSQL, que é um espaço de chaves à parte do das
    // travas por celular (essas usam um número só): as duas nunca se confundem.
    private const int SendingLockNamespace = 1701;
    private const int SendingLockKey = 1;

    // De quanto em quanto tempo quem espera a vez de enviar tenta de novo.
    private static readonly TimeSpan SendingPoll = TimeSpan.FromMilliseconds(25);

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

    public async Task<IReadOnlyList<DateTimeOffset>> NewestCreatedSince(
        DateTimeOffset since,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // O índice por data atende a busca e a ordem; o limite impede que a lista cresça com o teto configurado.
        return await db.LoginChallenges
            .AsNoTracking()
            .Where(challenge => challenge.CreatedAt > since)
            .OrderByDescending(challenge => challenge.CreatedAt)
            .Select(challenge => challenge.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryLockSending(TimeSpan wait, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // Sem fila do banco: cada tentativa é uma consulta que não espera, e o prazo é contado aqui. Esperar dentro do
        // banco (pg_advisory_xact_lock com lock_timeout) abortaria a transação do pedido ao estourar o prazo.
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var acquired = await db.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({SendingLockNamespace}, {SendingLockKey}) AS \"Value\"")
                .SingleAsync(cancellationToken);
            if (acquired)
            {
                return true;
            }

            if (Stopwatch.GetElapsedTime(started) >= wait)
            {
                return false;
            }

            await Task.Delay(SendingPoll, cancellationToken);
        }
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
