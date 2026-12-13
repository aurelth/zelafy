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

    public async Task<User?> FindByPhone(PhoneNumber phone, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Phone == phone, cancellationToken);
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
}
