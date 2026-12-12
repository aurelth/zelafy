using Microsoft.Extensions.Logging;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

// Os ids de evento e os nomes das propriedades (Kind, Request, Outcome, ElapsedMs, ErrorCode e ErrorType) são o
// contrato com painéis e alertas: mudá-los quebra consultas salvas. Nenhuma propriedade carrega o conteúdo do pedido.
// Fica numa classe sem genéricos porque o gerador de LoggerMessage não aceita tipo genérico.
internal static partial class RequestLog
{
    [LoggerMessage(
        EventId = 1001,
        Message = "{Kind} {Request} {Outcome} in {ElapsedMs} ms")]
    public static partial void Completed(
        ILogger logger, LogLevel level, string kind, string request, string outcome, double elapsedMs);

    [LoggerMessage(
        EventId = 1002,
        Message = "{Kind} {Request} {Outcome} with {ErrorType} {ErrorCode} in {ElapsedMs} ms")]
    public static partial void Failed(
        ILogger logger, LogLevel level, string kind, string request, string outcome, string errorType, string errorCode, double elapsedMs);

    [LoggerMessage(
        EventId = 1003,
        Level = LogLevel.Error,
        Message = "{Kind} {Request} {Outcome} in {ElapsedMs} ms")]
    public static partial void Threw(
        ILogger logger, Exception exception, string kind, string request, string outcome, double elapsedMs);

    [LoggerMessage(
        EventId = 1004,
        Level = LogLevel.Information,
        Message = "{Kind} {Request} {Outcome} in {ElapsedMs} ms")]
    public static partial void Canceled(
        ILogger logger, string kind, string request, string outcome, double elapsedMs);
}
