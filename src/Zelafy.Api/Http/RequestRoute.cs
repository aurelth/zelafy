using Microsoft.AspNetCore.Diagnostics;

namespace Zelafy.Api.Http;

internal static class RequestRoute
{
    public const string Unmatched = "unmatched";

    /// <summary>
    /// O padrão da rota ("/orders/{id}"), nunca o caminho real: o caminho pode trazer um dado pessoal.
    /// Depois de uma exceção o middleware limpa o endpoint, então o original vem do recurso da exceção.
    /// </summary>
    public static string Of(HttpContext context)
    {
        var endpoint = context.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? context.GetEndpoint();

        return (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? Unmatched;
    }
}
