using Microsoft.AspNetCore.Http.Features;

namespace Zelafy.Api.Http;

/// <summary>
/// O tamanho máximo do corpo de uma rota, marcado na própria rota (<see cref="LimitRequestBody"/>). O limite padrão do
/// servidor é largo demais para uma foto de documento: esta é a cerca de fora (a regra exata de 10 MB é do módulo).
/// </summary>
internal sealed record RequestBodyLimitMetadata(long MaxBytes);

internal static class RequestBodyLimit
{
    public static TBuilder LimitRequestBody<TBuilder>(this TBuilder builder, long maxBytes)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        return builder.WithMetadata(new RequestBodyLimitMetadata(maxBytes));
    }

    /// <summary>
    /// Barra, antes de ler o corpo, o pedido que já diz ser maior que o limite da rota (413) e, para o que não diz
    /// (corpo em pedaços), manda o servidor cortar a leitura no limite. O corte vira a mesma resposta 413 pelo tratador
    /// de exceção.
    /// </summary>
    public static async Task Apply(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var limit = context.GetEndpoint()?.Metadata.GetMetadata<RequestBodyLimitMetadata>();
        if (limit is null)
        {
            await next(context);
            return;
        }

        if (context.Request.ContentLength > limit.MaxBytes)
        {
            await ProblemResponse.WriteAsync(
                context,
                StatusCodes.Status413PayloadTooLarge,
                HttpProblemCodes.For(StatusCodes.Status413PayloadTooLarge),
                "O arquivo enviado é grande demais.");
            return;
        }

        var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = limit.MaxBytes;
        }

        await next(context);
    }
}
