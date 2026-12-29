using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Contracts;

namespace Zelafy.Identity.Application;

internal sealed class UserContacts(IUserRepository users) : IUserContacts
{
    public async Task<string?> FindPhone(Guid userId, CancellationToken cancellationToken)
        => (await users.FindMany([userId], cancellationToken)).SingleOrDefault()?.Phone.E164;
}
