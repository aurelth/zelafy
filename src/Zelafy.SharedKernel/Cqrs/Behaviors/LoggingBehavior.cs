using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

/// <summary>
/// O comportamento mais externo: abre a atividade do pedido, mede a duração e registra o desfecho
/// (log, rastro e métricas) de tudo o que está por dentro, inclusive a validação e a transação.
/// Nunca registra o conteúdo do pedido, só o nome: ele pode trazer dado pessoal.
/// </summary>
internal sealed class LoggingBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    // Um valor por tipo de pedido fechado: nada é montado a cada chamada.
    private static readonly string RequestName = typeof(TRequest).Name;
    private static readonly bool IsCommand = typeof(IBaseCommand).IsAssignableFrom(typeof(TRequest));
    private static readonly string Kind = IsCommand ? "Command" : "Query";
    private static readonly string ActivityName = $"{Kind} {RequestName}";

    private readonly ILogger<TRequest> _logger;
    private readonly TimeProvider _timeProvider;

    public LoggingBehavior(ILogger<TRequest> logger, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        using var activity = CqrsTelemetry.Source.StartActivity(ActivityName);
        activity?.SetTag(CqrsTelemetry.RequestNameTag, RequestName);
        activity?.SetTag(CqrsTelemetry.RequestKindTag, Kind);
        var started = _timeProvider.GetTimestamp();

        TResult result;
        try
        {
            result = await next();
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            // O cliente desistiu: não é falha do servidor.
            Record(activity, started, Outcome.Canceled, exception: exception);
            throw;
        }
        catch (Exception exception)
        {
            Record(activity, started, Outcome.Exception, exception: exception);
            throw;
        }

        if (result.IsFailure)
        {
            Record(activity, started, Outcome.Failure, result.Error);
        }
        else
        {
            Record(activity, started, Outcome.Success);
        }

        return result;
    }

    private void Record(Activity? activity, long started, Outcome outcome, Error? error = null, Exception? exception = null)
    {
        var elapsed = _timeProvider.GetElapsedTime(started).TotalMilliseconds;
        var outcomeName = outcome.Name();

        RecordTelemetry(activity, outcome, outcomeName, error, elapsed);

        switch (outcome)
        {
            case Outcome.Success:
                // Consulta com sucesso é o que mais acontece: só aparece com o nível Debug ligado.
                RequestLog.Completed(_logger, IsCommand ? LogLevel.Information : LogLevel.Debug, Kind, RequestName, outcomeName, elapsed);
                break;
            case Outcome.Failure:
                RequestLog.Failed(_logger, LevelOf(error!.Type), Kind, RequestName, outcomeName, error.Type.ToString(), error.Code, elapsed);
                break;
            case Outcome.Canceled:
                RequestLog.Canceled(_logger, Kind, RequestName, outcomeName, elapsed);
                break;
            default:
                RequestLog.Threw(_logger, exception!, Kind, RequestName, outcomeName, elapsed);
                break;
        }
    }

    private static void RecordTelemetry(Activity? activity, Outcome outcome, string outcomeName, Error? error, double elapsed)
    {
        var tags = new TagList
        {
            { CqrsTelemetry.RequestNameTag, RequestName },
            { CqrsTelemetry.RequestKindTag, Kind },
            { CqrsTelemetry.OutcomeTag, outcomeName },
        };
        CqrsTelemetry.Requests.Add(1, tags);
        CqrsTelemetry.Duration.Record(elapsed, tags);

        if (activity is null)
        {
            return;
        }

        activity.SetTag(CqrsTelemetry.OutcomeTag, outcomeName);
        if (error is not null)
        {
            // O código do erro fica só no rastro: como tag de métrica, cada código novo criaria uma série nova.
            activity.SetTag(CqrsTelemetry.ErrorCodeTag, error.Code);
        }

        if (outcome is Outcome.Failure or Outcome.Exception)
        {
            activity.SetStatus(ActivityStatusCode.Error);
        }
    }

    // Falha esperada de quem usou errado não é problema do servidor; só a falha inesperada acende o alerta.
    private static LogLevel LevelOf(ErrorType type) => type switch
    {
        ErrorType.Unauthorized or ErrorType.Forbidden => LogLevel.Warning,
        ErrorType.Failure => LogLevel.Error,
        _ => LogLevel.Information,
    };
}
