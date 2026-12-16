using System.Security.Claims;

namespace Zelafy.Api.Http;

/// <summary>O que os endpoints leem do token de acesso, já validado pela autenticação.</summary>
internal static class UserClaims
{
    /// <summary>A claim "sub" do token de acesso: o id do usuário.</summary>
    public const string Subject = "sub";

    /// <summary>O id do usuário do token, ou falso se a claim não existe ou não é um id (um token que não é nosso).</summary>
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
    {
        ArgumentNullException.ThrowIfNull(user);

        return Guid.TryParse(user.FindFirstValue(Subject), out userId);
    }
}
