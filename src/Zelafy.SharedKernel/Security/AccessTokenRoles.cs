namespace Zelafy.SharedKernel.Security;

/// <summary>
/// Os códigos de papel (o valor da claim <see cref="AccessTokenClaims.Role"/>) que uma parte fora do Identity precisa
/// conhecer. Hoje só o do Admin: a API confere esse papel nas rotas do painel, e o Identity o escreve no token.
/// Os papéis que a pessoa escolhe no cadastro (cliente e profissional) ficam no domínio do Identity.
/// </summary>
public static class AccessTokenRoles
{
    /// <summary>Quem administra o Zelafy. Não se escolhe no cadastro: é dado por quem administra.</summary>
    public const string Admin = "admin";
}
