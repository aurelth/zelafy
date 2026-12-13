namespace Zelafy.Identity.Domain;

public enum ChallengeVerification
{
    /// <summary>O código confere: o desafio foi consumido e o login pode seguir.</summary>
    Accepted,

    /// <summary>O código não confere e ainda há tentativas.</summary>
    Rejected,

    /// <summary>Não há código válido: expirou, já foi usado ou o bloqueio dele acabou.</summary>
    Expired,

    /// <summary>As tentativas acabaram: o desafio está bloqueado.</summary>
    Locked,
}

/// <summary>
/// Um código de login enviado a um celular. Guarda só o resumo (hash) do código, nunca o código.
/// Cada desafio vale uma vez: confirmado, expirado ou bloqueado, não volta a servir.
/// </summary>
public sealed class LoginChallenge
{
    private LoginChallenge(Guid id, PhoneNumber phone, string codeHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        Id = id;
        Phone = phone;
        CodeHash = codeHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; }

    public PhoneNumber Phone { get; }

    public string CodeHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public static LoginChallenge Issue(Guid id, PhoneNumber phone, string codeHash, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);
        return new LoginChallenge(id, phone, codeHash, now, now + lifetime);
    }

    public bool IsLocked(DateTimeOffset now) => LockedUntil is { } until && now < until;

    /// <summary>
    /// Confere uma tentativa. Quem compara o código com o resumo é quem chama (<paramref name="codeMatches"/>):
    /// o desafio só decide o que a tentativa significa.
    /// </summary>
    public ChallengeVerification Verify(bool codeMatches, DateTimeOffset now, int maxAttempts, TimeSpan lockDuration)
    {
        if (LockedUntil is not null)
        {
            // Um desafio que chegou a ser bloqueado não volta a valer, nem depois de o bloqueio acabar.
            return IsLocked(now) ? ChallengeVerification.Locked : ChallengeVerification.Expired;
        }

        if (ConsumedAt is not null || now >= ExpiresAt)
        {
            return ChallengeVerification.Expired;
        }

        if (codeMatches)
        {
            ConsumedAt = now;
            return ChallengeVerification.Accepted;
        }

        FailedAttempts++;
        if (FailedAttempts < maxAttempts)
        {
            return ChallengeVerification.Rejected;
        }

        LockedUntil = now + lockDuration;
        return ChallengeVerification.Locked;
    }
}
