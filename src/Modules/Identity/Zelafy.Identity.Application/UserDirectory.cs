using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Contracts;

namespace Zelafy.Identity.Application;

internal sealed class UserDirectory(IUserRepository users) : IUserDirectory
{
    public async Task<IReadOnlyDictionary<Guid, UserCard>> Find(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, UserCard>();
        }

        var found = await users.FindMany([.. userIds.Distinct()], cancellationToken);

        // Quem ainda não concluiu o cadastro não tem nome: não há o que mostrar.
        return found
            .Where(user => user.Name is not null)
            .ToDictionary(
                user => user.Id,
                user => new UserCard(user.Id, user.Name!.Value, user.Name.ShortName(), user.Phone.Masked, user.PhotoId));
    }
}
