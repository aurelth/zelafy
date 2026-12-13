using Zelafy.Api.Versioning;

namespace Zelafy.Api.Endpoints;

internal sealed class VersionEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
        => endpoints.MapGet(
            "/api/version",
            (AppVersionInfo version, HttpResponse response) =>
            {
                response.Headers.CacheControl = "no-store";
                return Results.Ok(new VersionResponse(version.Value));
            });

    private sealed record VersionResponse(string Version);
}
