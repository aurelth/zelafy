using System.Globalization;

namespace Zelafy.Api.Http;

/// <summary>
/// Uma resposta de erro que não nasce de um <c>Result</c> com falha, mas de um estado normal do negócio
/// (código errado, pedido de código cedo demais). Tem o mesmo formato das demais e, quando o cliente precisa
/// esperar, leva o cabeçalho <c>Retry-After</c> junto com o campo <c>retryAfterSeconds</c>.
/// </summary>
internal sealed class ProblemHttpResult(
    int statusCode,
    string code,
    string detail,
    int? retryAfterSeconds = null,
    int? attemptsLeft = null) : IResult
{
    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        Dictionary<string, object?> extensions = [];
        if (retryAfterSeconds is { } wait)
        {
            extensions["retryAfterSeconds"] = wait;
            httpContext.Response.Headers.RetryAfter = wait.ToString(CultureInfo.InvariantCulture);
        }

        if (attemptsLeft is { } left)
        {
            extensions["attemptsLeft"] = left;
        }

        return ProblemResponse.WriteAsync(httpContext, statusCode, code, detail, extensions: extensions);
    }
}
