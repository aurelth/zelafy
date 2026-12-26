using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Application;

/// <summary>Monta o <see cref="CurrentUser"/> a partir do usuário: um lugar só para a consulta e o cadastro mostrarem o mesmo.</summary>
internal static class CurrentUsers
{
    public static CurrentUser Of(User user)
        => new(
            user.Id,
            user.Phone.Masked,
            user.Name?.Value,
            [.. user.Roles.Select(UserRoles.Code)],
            user.IsProfileComplete,
            user.CreatedAt,
            user.PhotoId,
            user.PhotoRemovedByTeam);
}
