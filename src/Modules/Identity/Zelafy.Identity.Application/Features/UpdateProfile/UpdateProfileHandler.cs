using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.UpdateProfile;

internal sealed class UpdateProfileHandler(IUserRepository users)
    : ICommandHandler<UpdateProfileCommand, CurrentUser>
{
    public async Task<Result<CurrentUser>> Handle(UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        // O validador já recusou o nome inválido; aqui ele só é convertido. O segundo teste é para o handler não
        // depender de quem o chama.
        var name = PersonName.Create(command.Name);
        if (name.IsFailure)
        {
            return Result.Failure<CurrentUser>(name.Error);
        }

        // Trava o usuário até o fim da transação, como o cadastro faz: duas trocas ao mesmo tempo passam uma de cada vez.
        var user = await users.FindForUpdate(command.UserId, cancellationToken);
        if (user is null)
        {
            // Um token válido de um usuário que não existe mais: a resposta é a de um token ruim.
            return Result.Failure<CurrentUser>(IdentityErrors.SessionInvalid);
        }

        var renamed = user.Rename(name.Value);
        if (renamed.IsFailure)
        {
            return Result.Failure<CurrentUser>(renamed.Error);
        }

        await users.UpdateProfile(user, cancellationToken);
        return CurrentUsers.Of(user);
    }
}
