using Microsoft.Extensions.Logging;

namespace Zelafy.Identity.Infrastructure.Delivery;

// Ids de evento do módulo: 4001 a 4007 (os de 1xxx são do CQRS, 2xxx da API e 3xxx da persistência).
internal static partial class IdentityLog
{
    // Só o remetente de desenvolvimento escreve o código: por isso o nível é Warning, para não passar despercebido.
    [LoggerMessage(
        EventId = 4001,
        Level = LogLevel.Warning,
        Message = "Código de login de {Phone} (remetente de desenvolvimento): {Code}")]
    public static partial void CodeLogged(ILogger logger, string phone, string code);

    [LoggerMessage(
        EventId = 4002,
        Level = LogLevel.Error,
        Message = "Nenhum provedor de SMS está configurado: o código de login não foi enviado")]
    public static partial void NoProvider(ILogger logger);

    // Os três eventos do envio pelo Brevo levam só o status, a duração e o messageId: nunca o código, o celular, o
    // texto do SMS, a chave da API nem o corpo da resposta.
    [LoggerMessage(
        EventId = 4003,
        Level = LogLevel.Information,
        Message = "SMS ({Kind}) aceito pelo Brevo: status {StatusCode}, {ElapsedMs} ms, messageId {MessageId}")]
    public static partial void SmsAccepted(ILogger logger, string kind, int statusCode, long elapsedMs, string messageId);

    [LoggerMessage(
        EventId = 4004,
        Level = LogLevel.Error,
        Message = "O Brevo recusou o SMS ({Kind}): status {StatusCode}, {ElapsedMs} ms, código {BrevoCode}, motivo {Reason}")]
    public static partial void SmsRejected(ILogger logger, string kind, int statusCode, long elapsedMs, string brevoCode, string reason);

    [LoggerMessage(
        EventId = 4005,
        Level = LogLevel.Error,
        Message = "Não foi possível falar com o Brevo para enviar o SMS ({Kind}): {Reason}, {ElapsedMs} ms")]
    public static partial void SmsUnreachable(ILogger logger, string kind, string reason, long elapsedMs);

    // Os avisos por SMS (decisão sobre o cadastro): só o remetente de desenvolvimento escreve o texto, e com o celular mascarado.
    [LoggerMessage(
        EventId = 4006,
        Level = LogLevel.Warning,
        Message = "Aviso por SMS para {Phone} (remetente de desenvolvimento): {Text}")]
    public static partial void TextLogged(ILogger logger, string phone, string text);

    [LoggerMessage(
        EventId = 4007,
        Level = LogLevel.Error,
        Message = "Nenhum provedor de SMS está configurado: o aviso não foi enviado")]
    public static partial void NoTextProvider(ILogger logger);
}
