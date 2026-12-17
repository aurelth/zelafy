using Zelafy.SharedKernel.Security;

namespace Zelafy.Identity.Domain;

/// <summary>
/// Os papéis da pessoa. O mesmo celular pode ter mais de um: os papéis são um conjunto no usuário, nunca uma coluna
/// única. Cliente e profissional a pessoa escolhe no cadastro. O Admin não se escolhe: é dado por quem administra
/// (hoje, direto no banco) e nenhuma rota do cadastro o aceita.
/// </summary>
public enum UserRole
{
    Client = 1,
    Professional = 2,
    Admin = 3,
}

/// <summary>Como o papel aparece fora do domínio (corpo da API e token de acesso): um texto estável, em minúsculas.</summary>
public static class UserRoles
{
    public const string ClientCode = "client";

    public const string ProfessionalCode = "professional";

    /// <summary>O código do Admin é o mesmo que a API confere nas rotas do painel (um texto só, escrito num lugar só).</summary>
    public const string AdminCode = AccessTokenRoles.Admin;

    public static string Code(this UserRole role) => role switch
    {
        UserRole.Client => ClientCode,
        UserRole.Professional => ProfessionalCode,
        UserRole.Admin => AdminCode,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Papel desconhecido."),
    };

    /// <summary>
    /// Os papéis com que a pessoa pode começar no cadastro: só "client" e "professional", exatos (o contrato com o
    /// front-end não aceita variações de caixa nem espaços). "admin" é recusado de propósito: ninguém vira Admin
    /// pelo cadastro.
    /// </summary>
    public static bool TryParse(string? code, out UserRole role)
    {
        switch (code)
        {
            case ClientCode:
                role = UserRole.Client;
                return true;
            case ProfessionalCode:
                role = UserRole.Professional;
                return true;
            default:
                role = default;
                return false;
        }
    }
}
