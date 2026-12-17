using Zelafy.Api.Hosting;
using Zelafy.Api.Http;

namespace Zelafy.Api.Endpoints.Admin;

/// <summary>
/// Como nasce todo grupo de rotas do painel: sob <c>/api/admin</c>, exigindo o papel de Admin e sem cache. É o único
/// jeito de criar um grupo do painel, e por isso uma rota nova nasce protegida (um teste confere todas as rotas).
/// </summary>
internal static class AdminGroups
{
    public const string Prefix = "/api/admin";

    public static RouteGroupBuilder Create(IEndpointRouteBuilder endpoints, string path = "")
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return endpoints.MapGroup(Prefix + path)
            .AddEndpointFilter(NoStoreFilter.Apply)
            .RequireAuthorization(AuthorizationPolicies.Admin);
    }
}
