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

    // Abrir a foto de um documento é o que há de mais sensível no painel: fica registrado que abriram e qual tipo, nunca
    // de quem é, o nome do arquivo nem quem abriu (o pedido já traz a correlação para quem precisar investigar).
    [LoggerMessage(
        EventId = 5003,
        Level = LogLevel.Information,
        Message = "Foto de documento aberta pelo painel do Admin ({DocumentType})")]
    public static partial void DocumentOpenedByReviewer(ILogger logger, string documentType);

    [LoggerMessage(
        EventId = 5004,
        Level = LogLevel.Error,
        Message = "O documento existe no banco e o arquivo não está no armazenamento ({DocumentType})")]
    public static partial void DocumentFileMissing(ILogger logger, string documentType);

    // Os avisos por SMS: o tipo do aviso e as tentativas bastam; nunca a pessoa, o celular nem o texto.
    [LoggerMessage(
        EventId = 5005,
        Level = LogLevel.Information,
        Message = "Aviso por SMS aceito pelo provedor ({Kind}), tentativa {Attempt}")]
    public static partial void NoticeSent(ILogger logger, string kind, int attempt);

    [LoggerMessage(
        EventId = 5006,
        Level = LogLevel.Warning,
        Message = "O aviso por SMS não saiu ({Kind}), tentativa {Attempt} de {MaxAttempts}; será repetido")]
    public static partial void NoticeWillBeRetried(ILogger logger, string kind, int attempt, int maxAttempts);

    [LoggerMessage(
        EventId = 5007,
        Level = LogLevel.Error,
        Message = "Desistimos do aviso por SMS ({Kind}) depois de {Attempts} tentativas: a pessoa só verá a novidade ao abrir o Zelafy")]
    public static partial void NoticeGivenUp(ILogger logger, string kind, int attempts);

    [LoggerMessage(
        EventId = 5008,
        Level = LogLevel.Information,
        Message = "O aviso por SMS ({Kind}) não vale mais, porque o que ele conta já mudou; não foi enviado")]
    public static partial void NoticeNoLongerApplies(ILogger logger, string kind);

    [LoggerMessage(
        EventId = 5009,
        Level = LogLevel.Error,
        Message = "O envio do aviso por SMS lançou uma exceção ({ExceptionType}); conta como tentativa")]
    public static partial void NoticeSendThrew(ILogger logger, string exceptionType);

    // O pagamento: a forma basta; nunca quem paga, o valor nem a contratação.
    [LoggerMessage(EventId = 5010, Level = LogLevel.Information, Message = "Contratação paga ({Method})")]
    public static partial void HirePaid(ILogger logger, string method);

    [LoggerMessage(EventId = 5011, Level = LogLevel.Information, Message = "O banco recusou um pagamento ({Method})")]
    public static partial void PaymentDeclined(ILogger logger, string method);

    [LoggerMessage(EventId = 5012, Level = LogLevel.Information, Message = "O provedor aceitou a devolução de uma contratação desfeita")]
    public static partial void HireRefunded(ILogger logger);

    [LoggerMessage(EventId = 5013, Level = LogLevel.Warning, Message = "O provedor ainda não aceitou a devolução de uma contratação desfeita; será pedida de novo")]
    public static partial void RefundNotAccepted(ILogger logger);
}
