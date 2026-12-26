using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Application;

/// <summary>
/// O que tirar uma foto tem de igual, seja a própria pessoa ou a equipe: travar a pessoa, tirar a foto e pôr o arquivo na
/// lista dos que serão apagados, tudo na mesma transação. O que muda (avisar ou não) é de quem chama.
/// </summary>
internal sealed class ProfilePhotoRemoval(IUserRepository users, IDiscardedPhotoRepository discards, TimeProvider time)
{
    /// <summary>A pessoa como ficou, ou nulo se ela não existe. Quem já não tinha foto volta como estava, sem gravação.</summary>
    public async Task<User?> Remove(Guid userId, Action<User> remove, CancellationToken cancellationToken)
    {
        var user = await users.FindForUpdate(userId, cancellationToken);
        if (user?.PhotoKey is not { } key)
        {
            return user;
        }

        remove(user);
        await users.UpdatePhoto(user, cancellationToken);
        await discards.Add(key, time.GetUtcNow(), cancellationToken);
        return user;
    }
}
