using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.RemoveProfilePhoto;

internal sealed class RemoveProfilePhotoHandler(ProfilePhotoRemoval removal)
    : ICommandHandler<RemoveProfilePhotoCommand, CurrentUser>
{
    public async Task<Result<CurrentUser>> Handle(RemoveProfilePhotoCommand command, CancellationToken cancellationToken)
    {
        var user = await removal.Remove(command.UserId, person => person.RemovePhoto(), cancellationToken);

        // Um token válido de um usuário que não existe mais: a resposta é a de um token ruim.
        return user is null
            ? Result.Failure<CurrentUser>(IdentityErrors.SessionInvalid)
            : CurrentUsers.Of(user);
    }
}
