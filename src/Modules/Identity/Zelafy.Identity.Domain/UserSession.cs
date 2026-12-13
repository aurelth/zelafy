namespace Zelafy.Identity.Domain;

public enum SessionState
{
    Active,

    /// <summary>Já foi trocada por uma sessão nova; apresentá-la de novo é sinal de roubo.</summary>
    Rotated,

    Revoked,
    Expired,
}

/// <summary>
/// Uma sessão de login, guardada pelo resumo do refresh token. Toda sessão pertence a uma família: a troca do
/// token (rotação) cria a sessão seguinte na mesma família, e revogar a família encerra todas.
/// </summary>
public sealed class UserSession
{
    private UserSession(Guid id, Guid userId, Guid familyId, string tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        Id = id;
        UserId = userId;
        FamilyId = familyId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid Id { get; }

    public Guid UserId { get; }

    public Guid FamilyId { get; }

    public string TokenHash { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public DateTimeOffset? RotatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static UserSession Start(
        Guid id,
        Guid userId,
        Guid familyId,
        string tokenHash,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        return new UserSession(id, userId, familyId, tokenHash, now, now + lifetime);
    }

    public SessionState StateAt(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return SessionState.Revoked;
        }

        if (RotatedAt is not null)
        {
            return SessionState.Rotated;
        }

        return now >= ExpiresAt ? SessionState.Expired : SessionState.Active;
    }

    public void MarkRotated(DateTimeOffset now)
    {
        if (StateAt(now) != SessionState.Active)
        {
            throw new InvalidOperationException("Só uma sessão ativa pode ser trocada.");
        }

        RotatedAt = now;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
