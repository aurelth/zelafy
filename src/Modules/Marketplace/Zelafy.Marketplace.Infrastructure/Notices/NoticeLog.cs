using Microsoft.Extensions.Logging;

namespace Zelafy.Marketplace.Infrastructure.Notices;

// Ids de evento 5101 em diante: os de 5001 a 5099 são da aplicação do módulo. Só o tipo da exceção, nunca o que ela diz.
internal static partial class NoticeLog
{
    [LoggerMessage(
        EventId = 5101,
        Level = LogLevel.Warning,
        Message = "A rotina de avisos por SMS falhou nesta rodada ({ExceptionType}); tenta de novo na próxima")]
    public static partial void RoundFailed(ILogger logger, string exceptionType);

    [LoggerMessage(
        EventId = 5102,
        Level = LogLevel.Information,
        Message = "A rotina de avisos por SMS está desligada (Marketplace:Notices:PollInterval é zero): os avisos esperam")]
    public static partial void Disabled(ILogger logger);
}
