using Microsoft.Extensions.Logging;

namespace Zelafy.Identity.Application;

// Os ids seguem os do módulo (4xxx). Nenhuma mensagem diz de quem é a foto, onde ela está nem quem mexeu nela: só o tipo
// da exceção, que ajuda a achar a causa sem expor dado pessoal (o pedido já traz a correlação para quem investigar).
internal static partial class ProfilePhotoLog
{
    [LoggerMessage(
        EventId = 4008,
        Level = LogLevel.Warning,
        Message = "Não foi possível apagar do armazenamento uma foto de perfil que deixou de valer ({ExceptionType}); ela fica para a próxima limpeza")]
    public static partial void DiscardedPhotoNotDeleted(ILogger logger, string exceptionType);

    [LoggerMessage(
        EventId = 4009,
        Level = LogLevel.Warning,
        Message = "Não foi possível apagar do armazenamento a foto de um envio que não chegou a valer ({ExceptionType})")]
    public static partial void UploadedPhotoNotDeleted(ILogger logger, string exceptionType);

    [LoggerMessage(
        EventId = 4010,
        Level = LogLevel.Error,
        Message = "A foto de perfil existe no banco e o arquivo não está no armazenamento")]
    public static partial void PhotoFileMissing(ILogger logger);

    [LoggerMessage(
        EventId = 4011,
        Level = LogLevel.Information,
        Message = "Foto de perfil removida pela equipe")]
    public static partial void PhotoTakenDown(ILogger logger);
}
