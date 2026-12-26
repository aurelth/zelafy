using Zelafy.Api.Http;
using Zelafy.Identity.Application.Features.PurgeDiscardedPhotos;
using Zelafy.Identity.Application.Features.TakeDownProfilePhoto;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Admin;

/// <summary>
/// A foto de perfil das pessoas no painel do Admin: ver e tirar (imprópria, ou que não mostra a pessoa). O grupo herda de
/// <see cref="AdminGroups"/> o papel de Admin e o "sem cache".
/// </summary>
internal sealed class AdminPhotoEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var people = AdminGroups.Create(endpoints, "/people");

        people.MapGet("/{userId:guid}/photo", Photos.Open);
        people.MapDelete("/{userId:guid}/photo", TakeDown);
    }

    private static async Task<IResult> TakeDown(
        Guid userId,
        ICommandDispatcher commands,
        ILogger<AdminPhotoEndpoints> logger,
        CancellationToken cancellationToken)
    {
        var result = await commands.Dispatch(new TakeDownProfilePhotoCommand(userId), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedPhotosCommand(), logger);
        return result.ToHttpResult();
    }
}
