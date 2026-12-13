using Microsoft.AspNetCore.Diagnostics;

namespace Zelafy.Api.Http;

/// <summary>
/// Último recurso de toda requisição: registra a exceção uma única vez, com o rastro, e responde ProblemDetails
/// sem stack trace nem texto interno. Quem pode ser culpa do cliente (JSON malformado, corpo grande demais)
/// é um 4xx, não um 500.
/// </summary>
internal sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string ClientErrorDetail = "A requisição é inválida.";
    private const string InternalErrorDetail = "Ocorreu um erro inesperado. Informe o código de rastreio ao suporte.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var method = httpContext.Request.Method;
        var route = RequestRoute.Of(httpContext);

        if (exception is BadHttpRequestException badRequest)
        {
            ClientError(logger, method, route, badRequest.StatusCode);
            await ProblemResponse.WriteAsync(
                httpContext,
                badRequest.StatusCode,
                HttpProblemCodes.For(badRequest.StatusCode),
                ClientErrorDetail);
            return true;
        }

        UnhandledException(logger, exception, method, route);
        await ProblemResponse.WriteAsync(
            httpContext,
            StatusCodes.Status500InternalServerError,
            HttpProblemCodes.Internal,
            InternalErrorDetail);
        return true;
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Error, Message = "Erro nao tratado em {Method} {Route}")]
    private static partial void UnhandledException(ILogger logger, Exception exception, string method, string route);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Requisicao invalida em {Method} {Route} (status {Status})")]
    private static partial void ClientError(ILogger logger, string method, string route, int status);
}
