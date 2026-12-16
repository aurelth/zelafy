using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application;

internal sealed class UserRoleGrants(IUserRepository users) : IUserRoleGrants
{
    public async Task<Result> GrantProfessional(Guid userId, CancellationToken cancellationToken)
    {
        // Trava o usuário até o fim da transação, como o cadastro e a troca de nome: duas chamadas ao mesmo tempo
        // passam uma de cada vez, e a segunda já encontra o papel dado.
        var user = await users.FindForUpdate(userId, cancellationToken);
        if (user is null)
        {
            // Um token válido de um usuário que não existe mais: a resposta é a de um token ruim.
            return Result.Failure(IdentityErrors.SessionInvalid);
        }

        var alreadyHadIt = user.Roles.Contains(UserRole.Professional);

        var granted = user.GrantRole(UserRole.Professional);
        if (granted.IsFailure)
        {
            return granted;
        }

        // Quem já era profissional não precisa de gravação: o que não mudou não vai ao banco.
        if (!alreadyHadIt)
        {
            await users.UpdateProfile(user, cancellationToken);
        }

        return Result.Success();
    }
}
