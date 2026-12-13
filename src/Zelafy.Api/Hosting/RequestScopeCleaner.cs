using Serilog.Core;
using Serilog.Events;

namespace Zelafy.Api.Hosting;

/// <summary>
/// O ASP.NET abre, para cada requisição, um escopo de log com o caminho real ("/orders/12345"), o id da requisição
/// e o id da conexão, e o Serilog copia o escopo para todo evento. O caminho pode trazer um dado pessoal e os
/// outros dois só repetem o que o rastro e o identificador de correlação já dizem: saem de todo evento.
/// </summary>
internal sealed class RequestScopeCleaner : ILogEventEnricher
{
    private static readonly string[] Properties = ["RequestPath", "RequestId", "ConnectionId"];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var property in Properties)
        {
            logEvent.RemovePropertyIfPresent(property);
        }
    }
}
