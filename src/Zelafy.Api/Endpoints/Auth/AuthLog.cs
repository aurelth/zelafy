using Zelafy.Identity.Application.Features.RequestLoginCode;

namespace Zelafy.Api.Endpoints.Auth;

/// <summary>
/// O que o login registra além do log de requisição. Nunca o celular, o código nem o endereço de quem pediu:
/// só o motivo, que é o que quem opera precisa para saber se o teto está baixo ou se há abuso.
/// </summary>
internal static partial class AuthLog
{
    /// <summary>Registra o pedido de código que o teto global de SMS recusou. Os outros resultados não geram registro.</summary>
    public static void SmsCapacityRefusal(ILogger logger, LoginCodeRequestStatus status)
    {
        var reason = status switch
        {
            LoginCodeRequestStatus.HourlySmsLimitReached => "hour",
            LoginCodeRequestStatus.DailySmsLimitReached => "day",
            LoginCodeRequestStatus.SmsBusy => "busy",
            _ => null,
        };

        if (reason is not null)
        {
            SmsCapacityRefused(logger, reason);
        }
    }

    [LoggerMessage(EventId = 2004, Level = LogLevel.Warning, Message = "Pedido de codigo recusado pelo teto de SMS: {Reason}")]
    private static partial void SmsCapacityRefused(ILogger logger, string reason);
}
