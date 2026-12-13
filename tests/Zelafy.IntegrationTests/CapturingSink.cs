using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Zelafy.IntegrationTests;

/// <summary>Guarda todo evento que o Serilog escreve, para os testes lerem o que o host registrou.</summary>
internal sealed class CapturingSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyList<LogEvent> Events => [.. _events];

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>Os eventos de uma requisição: os que carregam o seu identificador de correlação.</summary>
    public IReadOnlyList<LogEvent> OfRequest(string correlationId)
        => [.. _events.Where(logEvent => logEvent.Text("CorrelationId") == correlationId)];
}

internal static class LogEventExtensions
{
    private const string RequestLogSource = "Serilog.AspNetCore.RequestLoggingMiddleware";

    /// <summary>O valor de texto de uma propriedade, ou null se não existir.</summary>
    public static string? Text(this LogEvent logEvent, string property)
        => logEvent.Properties.TryGetValue(property, out var value) && value is ScalarValue scalar
            ? scalar.Value?.ToString()
            : null;

    public static string? Source(this LogEvent logEvent) => logEvent.Text("SourceContext");

    public static bool IsRequestLog(this LogEvent logEvent) => logEvent.Source() == RequestLogSource;

    /// <summary>
    /// O evento inteiro (mensagem, propriedades e exceção) como o console o escreveria em JSON.
    /// Serve para provar que um texto não aparece em lugar nenhum do log.
    /// </summary>
    public static string Json(this LogEvent logEvent)
    {
        using var writer = new StringWriter();
        new RenderedCompactJsonFormatter().Format(logEvent, writer);
        return writer.ToString();
    }
}
