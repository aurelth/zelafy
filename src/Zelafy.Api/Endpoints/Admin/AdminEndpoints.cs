namespace Zelafy.Api.Endpoints.Admin;

/// <summary>
/// O painel administrativo. A conferência de quem pode entrar é do servidor: o grupo inteiro exige o papel de Admin
/// (a política <see cref="Zelafy.Api.Hosting.AuthorizationPolicies.Admin"/>), então uma rota nova do painel nasce protegida e uma
/// pessoa sem o papel recebe 403 (e quem não entrou, 401), seja qual for o que a tela mostra.
/// </summary>
internal sealed class AdminEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var admin = AdminGroups.Create(endpoints);

        // A tela do painel pergunta aqui antes de abrir: 204 para quem é Admin, 403 para os outros.
        admin.MapGet("/access", () => Results.NoContent());
    }
}
