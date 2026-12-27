using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.GetPublicCatalog;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// O catálogo que todos veem (a Home, o "Atender pelo Zelafy"): só o que está ligado, sem exigir login. Não vai para
/// cache, para o que o Admin liga ou desliga valer na próxima página aberta.
/// </summary>
internal sealed class CatalogEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
        => endpoints.MapGet("/api/marketplace/catalog", Get).AddEndpointFilter(NoStoreFilter.Apply);

    private static async Task<IResult> Get(IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetPublicCatalogQuery(), cancellationToken);
        return result.ToHttpResult();
    }
}
