using Microsoft.AspNetCore.Mvc;

namespace Zelafy.Api.Http;

internal static class ProblemResponse
{
    /// <summary>
    /// Escreve a resposta de erro. É o único caminho de escrita das nossas respostas de erro (erro de negócio e
    /// tratador de exceção), então todas têm o mesmo formato. Se o cliente não aceita JSON, só o status segue.
    /// <paramref name="extensions"/> são campos a mais que a tela precisa (o tempo de espera, as tentativas que restam);
    /// o "code", o "errors" e o "traceId" nunca podem ser trocados por eles.
    /// </summary>
    public static async Task WriteAsync(
        HttpContext context,
        int statusCode,
        string code,
        string detail,
        IReadOnlyDictionary<string, string[]>? errors = null,
        IReadOnlyDictionary<string, object?>? extensions = null)
    {
        var problem = new ProblemDetails { Status = statusCode, Detail = detail };
        problem.Extensions["code"] = code;
        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors;
        }

        foreach (var (name, value) in extensions ?? new Dictionary<string, object?>())
        {
            problem.Extensions[name] = value;
        }

        context.Response.StatusCode = statusCode;

        var service = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await service.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }
}
