using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Identity.Application.Features.GetProfilePhoto;

internal sealed class GetProfilePhotoHandler(IUserRepository users, IFileStorage storage, ILogger<GetProfilePhotoHandler> logger)
    : IQueryHandler<GetProfilePhotoQuery, ProfilePhotoContent>
{
    public async Task<Result<ProfilePhotoContent>> Handle(GetProfilePhotoQuery query, CancellationToken cancellationToken)
    {
        // Quem não existe e quem não tem foto têm a mesma resposta: não há foto para mostrar.
        var user = await users.Find(query.UserId, cancellationToken);
        if (user?.PhotoKey is not { } key)
        {
            return Result.Failure<ProfilePhotoContent>(IdentityErrors.PhotoUnavailable);
        }

        var content = await storage.Open(key, cancellationToken);
        if (content is null)
        {
            // A linha existe e o arquivo não: no desenvolvimento a memória se perde a cada partida; em produção é um problema.
            ProfilePhotoLog.PhotoFileMissing(logger);
            return Result.Failure<ProfilePhotoContent>(IdentityErrors.PhotoUnavailable);
        }

        return new ProfilePhotoContent(content, ProfilePhotoImage.ContentType);
    }
}
