using System.Diagnostics;
using Serilog.Context;

namespace Zelafy.Api.Http;

/// <summary>
/// Aceita ou gera o identificador de correlação, devolve-o no cabeçalho da resposta e o coloca em todo log
/// da requisição. Fica na frente de tudo, para valer também para as respostas de erro.
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[CorrelationId.HeaderName].ToString();
        var id = CorrelationId.IsValid(supplied) ? supplied : CorrelationId.NewId();

        // OnStarting, e não um cabeçalho já posto: o tratador de exceção limpa os cabeçalhos antes de responder o 500.
        context.Response.OnStarting(
            static state =>
            {
                var (response, correlationId) = ((HttpResponse, string))state;
                response.Headers[CorrelationId.HeaderName] = correlationId;
                return Task.CompletedTask;
            },
            (context.Response, id));

        Activity.Current?.SetTag("zelafy.correlation_id", id);

        using (LogContext.PushProperty(CorrelationId.LogProperty, id))
        {
            await next(context);
        }
    }
}
