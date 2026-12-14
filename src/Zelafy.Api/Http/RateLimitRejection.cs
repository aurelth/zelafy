using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Zelafy.Api.Http;

/// <summary>
/// A resposta de quem passou do limite de pedidos do seu endereço: 429 no mesmo formato das demais, com o tempo
/// de espera no cabeçalho <c>Retry-After</c> e no campo <c>retryAfterSeconds</c>. O log diz a política e a rota,
/// nunca o endereço (um IP é dado pessoal).
/// </summary>
internal static partial class RateLimitRejection
{
    private const string Detail = "Muitos pedidos deste endereço em pouco tempo. Tente de novo em instantes.";

    private const string UnknownPolicy = "unknown";

    // Só vale se o limitador não informar o tempo; as janelas que usamos sempre informam.
    private const int FallbackRetryAfterSeconds = 60;

    public static async ValueTask WriteAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var http = context.HttpContext;
        var policy = http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? UnknownPolicy;
        var logger = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RateLimitRejection).FullName!);
        Rejected(logger, policy, RequestRoute.Of(http));

        // Nada de uma resposta de limite fica em cache de navegador nem de proxy.
        http.Response.Headers.CacheControl = "no-store";

        await new ProblemHttpResult(
            StatusCodes.Status429TooManyRequests,
            HttpProblemCodes.RateLimited,
            Detail,
            RetryAfterSeconds(context.Lease)).ExecuteAsync(http);
    }

    internal static int RetryAfterSeconds(RateLimitLease lease)
        => lease.TryGetMetadata(MetadataName.RetryAfter, out var delay)
            ? Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds))
            : FallbackRetryAfterSeconds;

    [LoggerMessage(EventId = 2003, Level = LogLevel.Warning, Message = "Requisicao barrada pelo limite {Policy} em {Route}")]
    private static partial void Rejected(ILogger logger, string policy, string route);
}
