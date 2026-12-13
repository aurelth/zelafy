using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Api.Endpoints;

/// <summary>
/// As duas checagens que o Docker e o nginx usam. Ficam fora de /api de propósito: o nginx só encaminha /api,
/// então o mundo não vê. /healthz só diz que o processo responde; /healthz/ready diz se ele já pode receber
/// pedidos, hoje por causa do banco (o Redis entra com o cache). Nenhuma das duas explica o motivo de uma falha:
/// ele vai para o log.
/// </summary>
internal sealed class HealthEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
            "/healthz",
            (HttpResponse response) =>
            {
                response.Headers.CacheControl = "no-store";
                return Results.Text("ok");
            });

        endpoints.MapGet(
            "/healthz/ready",
            async (IDatabaseProbe database, HttpResponse response, CancellationToken cancellationToken) =>
            {
                response.Headers.CacheControl = "no-store";

                return await database.IsReachable(cancellationToken)
                    ? Results.Text("ready")
                    : Results.Text("unavailable", statusCode: StatusCodes.Status503ServiceUnavailable);
            });
    }
}
