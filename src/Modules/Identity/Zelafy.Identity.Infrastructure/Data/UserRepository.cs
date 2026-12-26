using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data;

internal sealed class UserRepository(IdentityDb access) : IUserRepository
{
    public async Task<User?> Find(Guid id, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id, cancellationToken);
    }

    public async Task<User?> FindForUpdate(Guid id, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // Trava a linha até o fim da transação: duas conclusões de cadastro ao mesmo tempo passam uma de cada vez, e a
        // segunda já encontra o cadastro concluído. Sem isto, as duas o veriam incompleto e as duas gravariam.
        var found = await db.Users
            .FromSql($"SELECT * FROM identity.users WHERE id = {id} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return found.SingleOrDefault();
    }

    public async Task<User?> FindByPhone(PhoneNumber phone, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Phone == phone, cancellationToken);
    }

    public async Task<IReadOnlyList<User>> FindMany(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        if (ids.Count == 0)
        {
            return [];
        }

        await using var db = await access.Open(cancellationToken);
        var wanted = ids.ToArray();
        return await db.Users.AsNoTracking().Where(user => wanted.Contains(user.Id)).ToListAsync(cancellationToken);
    }

    public async Task Add(User user, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(user, cancellationToken);
    }

    public async Task Update(User user, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(user, cancellationToken, nameof(User.LastLoginAt));
    }

    public async Task UpdateProfile(User user, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            user,
            cancellationToken,
            nameof(User.Name),
            nameof(User.Roles),
            nameof(User.TermsVersion),
            nameof(User.TermsAcceptedAt));
    }

    public async Task UpdatePhoto(User user, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(user, cancellationToken, nameof(User.PhotoId), nameof(User.PhotoRemovedByTeam));
    }
}
