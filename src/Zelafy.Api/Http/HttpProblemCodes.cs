namespace Zelafy.Api.Http;

internal static class HttpProblemCodes
{
    /// <summary>Código do erro interno inesperado (o 500 do tratador global).</summary>
    public const string Internal = "internal.error";

    /// <summary>Código do 429 do limite de pedidos por endereço (quem passou do limite na API toda, não só no login).</summary>
    public const string RateLimited = "http.rate_limited";

    /// <summary>
    /// Código estável para uma resposta que não nasceu de um erro de negócio (rota inexistente, JSON malformado...).
    /// O front-end decide pelo código, nunca pelo texto.
    /// </summary>
    public static string For(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "http.bad_request",
        StatusCodes.Status401Unauthorized => "http.unauthorized",
        StatusCodes.Status403Forbidden => "http.forbidden",
        StatusCodes.Status404NotFound => "http.not_found",
        StatusCodes.Status405MethodNotAllowed => "http.method_not_allowed",
        StatusCodes.Status408RequestTimeout => "http.request_timeout",
        StatusCodes.Status409Conflict => "http.conflict",
        StatusCodes.Status413PayloadTooLarge => "http.payload_too_large",
        StatusCodes.Status415UnsupportedMediaType => "http.unsupported_media_type",
        StatusCodes.Status429TooManyRequests => "http.too_many_requests",
        >= 500 => "http.server_error",
        _ => "http.client_error",
    };
}
