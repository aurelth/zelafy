using Zelafy.Api.Http;
using Zelafy.Identity.Application.Features.GetProfilePhoto;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints;

internal static class Photos
{
    /// <summary>
    /// A foto de perfil de uma pessoa, entregue pela API e nunca por um endereço público. O tipo é o que o servidor
    /// guardou; o "nosniff" impede o navegador de adivinhar outro.
    /// </summary>
    public static async Task<IResult> Open(Guid userId, HttpContext http, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetProfilePhotoQuery(userId), cancellationToken);
        return result.ToHttpResult(photo =>
        {
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(photo.Content, photo.ContentType);
        });
    }
}
