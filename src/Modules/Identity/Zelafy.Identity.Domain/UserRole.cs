namespace Zelafy.Identity.Domain;

/// <summary>
/// Os papéis que a pessoa escolhe no cadastro. O mesmo celular pode ter os dois: os papéis são um conjunto no usuário,
/// nunca uma coluna única. O Admin não está aqui de propósito: ele não se escolhe, é dado por quem administra.
/// </summary>
public enum UserRole
{
    Client = 1,
    Professional = 2,
}

/// <summary>Como o papel aparece fora do domínio (corpo da API e token de acesso): um texto estável, em minúsculas.</summary>
public static class UserRoles
{
    public const string ClientCode = "client";

    public const string ProfessionalCode = "professional";

    public static string Code(this UserRole role) => role switch
    {
        UserRole.Client => ClientCode,
        UserRole.Professional => ProfessionalCode,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Papel desconhecido."),
    };

    /// <summary>Só os dois códigos exatos valem: o contrato com o front-end não aceita variações de caixa nem espaços.</summary>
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
