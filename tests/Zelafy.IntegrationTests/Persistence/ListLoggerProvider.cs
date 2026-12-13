using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>Uma entrada de log como quem lê o log a vê: a mensagem e, se houver, a exceção inteira.</summary>
internal sealed record LogRecord(LogLevel Level, int EventId, string Category, string Message, Exception? Exception)
{
    public string Everything => Exception is null ? Message : $"{Message} {Exception}";
}

/// <summary>Guarda tudo que os loggers do host escrevem, em qualquer nível, para os testes lerem.</summary>
internal sealed class ListLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<LogRecord> _records = new();

    public IReadOnlyList<LogRecord> Records => [.. _records];

    public ILogger CreateLogger(string categoryName) => new ListLogger(categoryName, _records);

    public void Dispose()
    {
        // Nada a liberar: as entradas ficam para o teste conferir depois do host acabar.
    }

    private sealed class ListLogger(string category, ConcurrentQueue<LogRecord> records) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => records.Enqueue(new LogRecord(logLevel, eventId.Id, category, formatter(state, exception), exception));
    }
}
