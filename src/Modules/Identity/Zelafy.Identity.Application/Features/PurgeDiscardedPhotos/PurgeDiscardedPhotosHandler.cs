using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Identity.Application.Features.PurgeDiscardedPhotos;

internal sealed class PurgeDiscardedPhotosHandler(
    IDiscardedPhotoRepository discards,
    IFileStorage storage,
    ILogger<PurgeDiscardedPhotosHandler> logger)
    : ICommandHandler<PurgeDiscardedPhotosCommand, int>
{
    public async Task<Result<int>> Handle(PurgeDiscardedPhotosCommand command, CancellationToken cancellationToken)
        => await discards.Purge(
            storage,
            exception => ProfilePhotoLog.DiscardedPhotoNotDeleted(logger, exception.GetType().Name),
            cancellationToken);
}
