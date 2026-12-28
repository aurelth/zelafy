using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Endpoints.Marketplace;

internal static class OrderPhotoResults
{
    /// <summary>A foto de um pedido, com o "nosniff" que impede o navegador de adivinhar outro tipo.</summary>
    public static IResult ToPhoto(this Result<OrderPhotoContent> result, HttpContext http)
        => result.ToHttpResult(photo =>
        {
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(photo.Content, photo.ContentType);
        });
}
