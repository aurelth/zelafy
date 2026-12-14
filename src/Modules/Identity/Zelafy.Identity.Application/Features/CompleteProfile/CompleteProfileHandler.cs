using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.CompleteProfile;

internal sealed class CompleteProfileHandler(
    IUserRepository users,
    IAccessTokens accessTokens,
    IOptions<TermsOptions> terms,
    TimeProvider time)
    : ICommandHandler<CompleteProfileCommand, CompletedProfile>
{
    public async Task<Result<CompletedProfile>> Handle(CompleteProfileCommand command, CancellationToken cancellationToken)
    {
        // O validador já recusou nome e papel inválidos; aqui eles só são convertidos. O segundo teste é para o handler
        // não depender de quem o chama.
        var name = PersonName.Create(command.Name);
        if (name.IsFailure)
        {
            return Result.Failure<CompletedProfile>(name.Error);
        }

        if (!UserRoles.TryParse(command.Role, out var role))
        {
            return Result.Failure<CompletedProfile>(IdentityErrors.InvalidRole);
        }

        // Trava o usuário até o fim da transação: dois envios ao mesmo tempo passam um de cada vez, e o segundo já
        // encontra o cadastro concluído.
        var user = await users.FindForUpdate(command.UserId, cancellationToken);
        if (user is null)
        {
            // Um token válido de um usuário que não existe mais: a resposta é a de um token ruim.
            return Result.Failure<CompletedProfile>(IdentityErrors.SessionInvalid);
        }

        var now = time.GetUtcNow();
        var completed = user.CompleteProfile(name.Value, role, terms.Value.Version, now);
        if (completed.IsFailure)
        {
            return Result.Failure<CompletedProfile>(completed.Error);
        }

        await users.UpdateProfile(user, cancellationToken);

        var access = accessTokens.Issue(user, now);
        return new CompletedProfile(CurrentUsers.Of(user), access.Value, access.ExpiresAt);
    }
}
