using Microsoft.Extensions.Logging;

namespace Zelafy.Marketplace.Infrastructure.Hires;

// Ids de evento 5111 em diante, depois dos da rotina de avisos. Só o tipo da exceção, nunca o que ela diz.
internal static partial class HireLog
{
    [LoggerMessage(EventId = 5111, Level = LogLevel.Warning, Message = "A rotina das contratações falhou nesta rodada ({ExceptionType}); tenta de novo na próxima")]
    public static partial void RoundFailed(ILogger logger, string exceptionType);

    [LoggerMessage(
        EventId = 5112,
        Level = LogLevel.Information,
        Message = "A rotina das contratações está desligada (Marketplace:Hiring:PollInterval é zero): os pagamentos e as devoluções esperam")]
    public static partial void Disabled(ILogger logger);

    [LoggerMessage(EventId = 5113, Level = LogLevel.Error, Message = "Não deu para pôr uma contratação em dia com o provedor ({ExceptionType}); tenta de novo na próxima rodada")]
    public static partial void HireFailed(ILogger logger, string exceptionType);
}
