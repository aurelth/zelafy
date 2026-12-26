using Microsoft.Extensions.Logging;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.TakeDownProfilePhoto;

internal sealed class TakeDownProfilePhotoHandler(ProfilePhotoRemoval removal, ILogger<TakeDownProfilePhotoHandler> logger)
    : ICommandHandler<TakeDownProfilePhotoCommand>
{
    public async Task<Result> Handle(TakeDownProfilePhotoCommand command, CancellationToken cancellationToken)
    {
        var user = await removal.Remove(command.UserId, person => person.TakeDownPhoto(), cancellationToken);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        ProfilePhotoLog.PhotoTakenDown(logger);
        return Result.Success();
    }
}
