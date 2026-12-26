using System.Security.Claims;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Identity.Application.Features.PurgeDiscardedPhotos;
using Zelafy.Identity.Application.Features.RemoveProfilePhoto;
using Zelafy.Identity.Application.Features.SetProfilePhoto;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Auth;

/// <summary>
/// A foto de perfil da própria pessoa: ver, pôr (ou trocar) e tirar. Endpoints finos: a regra está no módulo Identity.
/// Fica fora do grupo de <c>/api/auth</c> para não gastar o limite de pedidos do login.
/// </summary>
internal sealed class ProfilePhotoEndpoints : IEndpointModule
{
    // A cerca de fora do envio: o 1 MB da foto recortada mais a folga do corpo multipart. A regra exata é do módulo.
    internal const long PhotoRequestLimitBytes = (1024 * 1024) + (64 * 1024);

    public void Map(IEndpointRouteBuilder endpoints)
    {
        var photo = endpoints.MapGroup("/api/profile/photo")
            .AddEndpointFilter(NoStoreFilter.Apply)
            .RequireAuthorization();

        photo.MapGet("/", Get);

        // Multipart, só com o token no cabeçalho (nunca cookie nesta rota): não há o que o antiforgery proteja.
        photo.MapPut("/", Set)
            .RequireRateLimiting(RateLimitPolicies.DocumentUpload)
            .LimitRequestBody(PhotoRequestLimitBytes)
            .DisableAntiforgery();
        photo.MapDelete("/", Remove);
    }

    private static async Task<IResult> Get(
        ClaimsPrincipal user,
        HttpContext http,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
        => user.TryGetUserId(out var userId)
            ? await Photos.Open(userId, http, queries, cancellationToken)
            : AuthProblems.ForSessionInvalid();

    private static async Task<IResult> Set(
        IFormFile? file,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<ProfilePhotoEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        // Sem o campo "file" a resposta é a mesma de um arquivo que não é foto: quem decide é o módulo.
        await using var content = file?.OpenReadStream() ?? Stream.Null;
        var result = await commands.Dispatch(new SetProfilePhotoCommand(userId, content), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedPhotosCommand(), logger);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Remove(
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<ProfilePhotoEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new RemoveProfilePhotoCommand(userId), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedPhotosCommand(), logger);
        return result.ToHttpResult();
    }
}
