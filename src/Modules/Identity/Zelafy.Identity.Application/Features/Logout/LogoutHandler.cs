using Zelafy.Identity.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.Logout;

internal sealed class LogoutHandler(ISessionRepository sessions, IRefreshTokens refreshTokens, TimeProvider time)
    : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        var session = await sessions.FindByTokenHash(refreshTokens.Hash(command.RefreshToken), cancellationToken);

        // Sair com um token que não existe também dá certo: quem chama não descobre quais tokens existem.
        if (session is not null)
        {
            await sessions.RevokeFamily(session.FamilyId, time.GetUtcNow(), cancellationToken);
        }

        return Result.Success();
    }
}
