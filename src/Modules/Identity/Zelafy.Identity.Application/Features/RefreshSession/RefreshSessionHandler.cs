using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.RefreshSession;

internal sealed class RefreshSessionHandler(
    ISessionRepository sessions,
    IUserRepository users,
    IRefreshTokens refreshTokens,
    SessionIssuer sessionIssuer,
    TimeProvider time)
    : ICommandHandler<RefreshSessionCommand, SessionRefresh>
{
    private static readonly SessionRefresh Rejected = new(SessionRefreshStatus.Rejected, null);

    public async Task<Result<SessionRefresh>> Handle(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var session = await sessions.FindByTokenHash(refreshTokens.Hash(command.RefreshToken), cancellationToken);

        if (session is null)
        {
            return Rejected;
        }

        switch (session.StateAt(now))
        {
            case SessionState.Active:
                return await Rotate(session, now, cancellationToken);

            case SessionState.Rotated:
                // Um token já trocado voltou: alguém guardou uma cópia. A família toda deixa de valer.
                await sessions.RevokeFamily(session.FamilyId, now, cancellationToken);
                return Rejected;

            default:
                return Rejected;
        }
    }

    private async Task<Result<SessionRefresh>> Rotate(UserSession session, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var user = await users.Find(session.UserId, cancellationToken);
        if (user is null)
        {
            await sessions.RevokeFamily(session.FamilyId, now, cancellationToken);
            return Rejected;
        }

        session.MarkRotated(now);
        await sessions.Update(session, cancellationToken);

        var tokens = await sessionIssuer.Start(user, session.FamilyId, now, cancellationToken);
        return new SessionRefresh(SessionRefreshStatus.Refreshed, tokens);
    }
}
