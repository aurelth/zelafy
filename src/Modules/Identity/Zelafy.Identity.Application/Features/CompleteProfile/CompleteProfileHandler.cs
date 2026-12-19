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
        // O validador já recusou nome, papel e aceite inválidos; aqui o nome e o papel só são convertidos. Os testes
        // repetidos são para o handler não depender de quem o chama: sem o aceite, nada é gravado.
        var name = PersonName.Create(command.Name);
        if (name.IsFailure)
        {
            return Result.Failure<CompletedProfile>(name.Error);
        }

        if (!UserRoles.TryParse(command.Role, out var role))
        {
            return Result.Failure<CompletedProfile>(IdentityErrors.InvalidRole);
        }

        if (!command.AcceptedTerms)
        {
            return Result.Failure<CompletedProfile>(IdentityErrors.TermsNotAccepted);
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
