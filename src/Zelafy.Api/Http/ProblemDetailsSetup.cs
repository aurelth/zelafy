using System.Diagnostics;

namespace Zelafy.Api.Http;

internal static class ProblemDetailsSetup
{
    /// <summary>
    /// Toda resposta de erro em ProblemDetails (RFC 9457) sai com "traceId" e com um "code" estável,
    /// venha ela de um erro de negócio, de uma rota inexistente ou de uma exceção.
    /// </summary>
    public static IServiceCollection AddZelafyProblemDetails(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddProblemDetails(options => options.CustomizeProblemDetails = Customize);
    }

    /// <summary>O id do rastro da requisição, o mesmo que aparece no log e no OpenTelemetry.</summary>
    public static string TraceIdOf(HttpContext context)
        => Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

    private static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;

        problem.Extensions["traceId"] = TraceIdOf(context.HttpContext);

        // O "code" de um erro de negócio já vem preenchido; o das respostas do framework (404, 405...) sai daqui.
        if (!problem.Extensions.ContainsKey("code"))
        {
            problem.Extensions["code"] = HttpProblemCodes.For(problem.Status ?? context.HttpContext.Response.StatusCode);
        }
    }
}
