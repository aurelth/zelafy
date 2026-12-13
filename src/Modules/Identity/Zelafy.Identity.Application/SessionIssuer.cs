using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Application;

/// <summary>Abre uma sessão de uma família: o login e a troca do token (rotação) fazem exatamente isto.</summary>
internal sealed class SessionIssuer(
    ISessionRepository sessions,
    IRefreshTokens refreshTokens,
    IAccessTokens accessTokens,
    IOptions<SessionOptions> options)
{
    public async Task<SessionTokens> Start(User user, Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var refresh = refreshTokens.New();
        var session = UserSession.Start(
            Guid.CreateVersion7(now),
            user.Id,
            familyId,
            refresh.Hash,
            now,
            options.Value.RefreshTokenLifetime);

        await sessions.Add(session, cancellationToken);

        var access = accessTokens.Issue(user, now);
        return new SessionTokens(access.Value, access.ExpiresAt, refresh.Value, session.ExpiresAt);
    }
}
