using Microsoft.Extensions.Logging;

namespace Zelafy.Persistence;

// Os ids de evento (3001 a 3003) são o contrato com painéis e alertas, como os do CQRS (1xxx) e os da API (2xxx).
// Nenhuma mensagem carrega a cadeia de conexão, SQL nem valor de parâmetro.
internal static partial class PersistenceLog
{
    [LoggerMessage(
        EventId = 3001,
        Level = LogLevel.Warning,
        Message = "A transação ainda estava aberta ao fim do escopo e foi desfeita")]
    public static partial void TransactionLeftOpen(ILogger logger);

    [LoggerMessage(
        EventId = 3002,
        Level = LogLevel.Warning,
        Message = "Não foi possível desfazer a transação; a conexão foi descartada")]
    public static partial void RollbackFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 3003,
        Level = LogLevel.Warning,
        Message = "O banco não respondeu à checagem de prontidão")]
    public static partial void NotReady(ILogger logger, Exception exception);
}
