using Microsoft.Extensions.Logging;

namespace Zelafy.Identity.Infrastructure.Delivery;

// Ids de evento do módulo: 4001 e 4002 (os de 1xxx são do CQRS, 2xxx da API e 3xxx da persistência).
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
}
