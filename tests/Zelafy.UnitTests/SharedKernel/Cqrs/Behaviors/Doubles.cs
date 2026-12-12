using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

// Dublês escritos à mão: registram a ordem das chamadas, que é o que os testes do pipeline precisam provar.

/// <summary>Registro compartilhado das chamadas, em ordem, com o token de cancelamento recebido em cada uma.</summary>
internal sealed class CallLog
{
    public List<string> Calls { get; } = [];

    public Dictionary<string, CancellationToken> Tokens { get; } = new();

    public void Add(string call, CancellationToken cancellationToken = default)
    {
        Calls.Add(call);
        Tokens[call] = cancellationToken;
    }
}

internal sealed class RecordingAtomicWork(CallLog log) : IAtomicWork
{
    /// <summary>Nome da operação que deve falhar ("Begin", "Commit" ou "Rollback"), se alguma.</summary>
    public string? FailOn { get; init; }

    public Task Begin(CancellationToken cancellationToken) => Record(nameof(Begin), cancellationToken);

    public Task Commit(CancellationToken cancellationToken) => Record(nameof(Commit), cancellationToken);

    public Task Rollback(CancellationToken cancellationToken) => Record(nameof(Rollback), cancellationToken);

    private Task Record(string call, CancellationToken cancellationToken)
    {
        log.Add(call, cancellationToken);

        if (FailOn == call)
        {
            throw new InvalidOperationException($"{call} failed.");
        }

        return Task.CompletedTask;
    }
}

internal sealed record LogEntry(
    LogLevel Level,
    int EventId,
    string Message,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> Properties);

internal sealed class LogSink
{
    public List<LogEntry> Entries { get; } = [];
}

/// <summary>Logger que guarda cada entrada, com as propriedades estruturadas, para os testes lerem.</summary>
internal sealed class RecordingLogger<T>(LogSink sink) : ILogger<T>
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
    {
        var properties = new Dictionary<string, object?>();
        if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
        {
            foreach (var (key, value) in pairs)
            {
                properties[key] = value;
            }
        }

        sink.Entries.Add(new LogEntry(logLevel, eventId.Id, formatter(state, exception), exception, properties));
    }
}

/// <summary>Relógio que só anda quando o teste manda, para a duração medida ser exata.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _milliseconds;

    public override long TimestampFrequency => 1_000;

    public override long GetTimestamp() => _milliseconds;

    public void Advance(TimeSpan duration) => _milliseconds += (long)duration.TotalMilliseconds;
}

internal static class PipelineDoubles
{
    /// <summary>Registra o que o pipeline pede ao host: logger, transação e o registro de chamadas.</summary>
    public static IServiceCollection AddPipelineDoubles(this IServiceCollection services)
    {
        services.AddSingleton<CallLog>();
        services.AddSingleton<LogSink>();
        services.AddSingleton(typeof(ILogger<>), typeof(RecordingLogger<>));
        services.AddScoped<IAtomicWork, RecordingAtomicWork>();
        return services;
    }
}
