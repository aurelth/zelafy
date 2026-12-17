namespace Zelafy.Api.Hosting;

/// <summary>Os nomes das políticas de autorização da API: um lugar só para a definição e para quem as usa.</summary>
internal static class AuthorizationPolicies
{
    /// <summary>Só quem tem o papel de Admin no token de acesso. Todas as rotas do painel passam por ela.</summary>
    public const string Admin = "admin";
}
