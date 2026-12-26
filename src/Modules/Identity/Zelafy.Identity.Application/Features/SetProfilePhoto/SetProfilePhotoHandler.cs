using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Identity.Application.Features.SetProfilePhoto;

internal sealed class SetProfilePhotoHandler(
    IUserRepository users,
    IDiscardedPhotoRepository discards,
    IFileStorage storage,
    TimeProvider time,
    ILogger<SetProfilePhotoHandler> logger)
    : ICommandHandler<SetProfilePhotoCommand, CurrentUser>
{
    public async Task<Result<CurrentUser>> Handle(SetProfilePhotoCommand command, CancellationToken cancellationToken)
    {
        // A foto é lida e conferida antes de travar a pessoa: um envio lento ou inválido não segura a trava.
        var photo = await ReadAndClean(command.Content, cancellationToken);
        if (photo.IsFailure)
        {
            return Result.Failure<CurrentUser>(photo.Error);
        }

        // Trava a pessoa até o fim da transação: de dois envios ao mesmo tempo, o segundo já vê a foto do primeiro e a
        // manda apagar.
        var user = await users.FindForUpdate(command.UserId, cancellationToken);
        if (user is null)
        {
            // Um token válido de um usuário que não existe mais: a resposta é a de um token ruim.
            return Result.Failure<CurrentUser>(IdentityErrors.SessionInvalid);
        }

        var replacedKey = user.PhotoKey;
        var changed = user.ChangePhoto(Guid.NewGuid());
        if (changed.IsFailure)
        {
            return Result.Failure<CurrentUser>(changed.Error);
        }

        // A chave é nova a cada envio: se esta transação for desfeita, a pessoa continua com a foto que já tinha.
        var key = user.PhotoKey!;
        using var content = new MemoryStream(photo.Value, writable: false);
        await storage.Put(key, content, ProfilePhotoImage.ContentType, cancellationToken);

        try
        {
            await users.UpdatePhoto(user, cancellationToken);
            if (replacedKey is not null)
            {
                await discards.Add(replacedKey, time.GetUtcNow(), cancellationToken);
            }
        }
#pragma warning disable CA1031 // Caminho de erro: apagar o arquivo novo e deixar a falha seguir.
        catch (Exception)
#pragma warning restore CA1031
        {
            await storage.DeleteQuietly(key, exception => ProfilePhotoLog.UploadedPhotoNotDeleted(logger, exception.GetType().Name));
            throw;
        }

        return CurrentUsers.Of(user);
    }

    private static async Task<Result<byte[]>> ReadAndClean(Stream source, CancellationToken cancellationToken)
    {
        using var file = new MemoryStream();
        return await source.ReadWithin(ProfilePhotoImage.MaxBytes, file, cancellationToken)
            ? ProfilePhotoImage.Clean(file.GetBuffer().AsSpan(0, (int)file.Length))
            : Result.Failure<byte[]>(IdentityErrors.PhotoTooLarge);
    }
}
