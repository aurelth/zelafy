using Microsoft.Extensions.Logging;

namespace Zelafy.Marketplace.Application;

// Os ids de evento 5001 em diante são o contrato com painéis e alertas, como os do CQRS (1xxx), da API (2xxx), da
// persistência (3xxx) e do Identity (4xxx). Nenhuma mensagem carrega a chave do arquivo, o nome que a pessoa deu, o
// id dela nem o que a exceção diz: só o tipo da exceção, que ajuda a achar a causa sem expor dado pessoal.
internal static partial class MarketplaceLog
{
    [LoggerMessage(
        EventId = 5001,
        Level = LogLevel.Warning,
        Message = "Não foi possível apagar do armazenamento um arquivo que deixou de valer ({ExceptionType}); ele fica para a próxima limpeza")]
    public static partial void DiscardedDocumentNotDeleted(ILogger logger, string exceptionType);

    [LoggerMessage(
        EventId = 5002,
        Level = LogLevel.Warning,
        Message = "Não foi possível apagar do armazenamento o arquivo de um envio que não chegou a valer ({ExceptionType})")]
    public static partial void UploadedDocumentNotDeleted(ILogger logger, string exceptionType);
}
