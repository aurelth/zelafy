namespace Zelafy.Api.Endpoints;

/// <summary>
/// Só diz que o processo responde (para o Docker e o nginx). Fica fora de /api de propósito: o nginx
/// só encaminha /api, então o mundo não vê. A checagem de banco e Redis vem com a persistência.
/// </summary>
internal sealed class HealthEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
        => endpoints.MapGet(
            "/healthz",
            (HttpResponse response) =>
            {
                response.Headers.CacheControl = "no-store";
                return Results.Text("ok");
            });
}
