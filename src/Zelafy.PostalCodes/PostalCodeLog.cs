using Microsoft.Extensions.Logging;

namespace Zelafy.PostalCodes;

// Ids de evento da procura de CEP: 6001 e 6002. Nenhum leva o CEP nem o endereço.
internal static partial class PostalCodeLog
{
    [LoggerMessage(EventId = 6001, Level = LogLevel.Warning, Message = "{Source} não respondeu a um CEP: {Reason}, {ElapsedMs} ms")]
    public static partial void NoAnswer(ILogger logger, string source, string reason, long elapsedMs);

    [LoggerMessage(EventId = 6002, Level = LogLevel.Warning, Message = "{Source} respondeu a um CEP com uma cidade que não reconhecemos ou de outro estado")]
    public static partial void AddressNotUsable(ILogger logger, string source);
}
