namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>O que o Marketplace registra além do log de requisição: só o tipo da exceção, nunca a chave do arquivo, o nome dele nem quem enviou.</summary>
internal static partial class MarketplaceLog
{
    [LoggerMessage(
        EventId = 2005,
        Level = LogLevel.Warning,
        Message = "A limpeza dos arquivos de documentos descartados falhou ({ExceptionType}); fica para a próxima")]
    public static partial void PurgeFailed(ILogger logger, string exceptionType);
}
