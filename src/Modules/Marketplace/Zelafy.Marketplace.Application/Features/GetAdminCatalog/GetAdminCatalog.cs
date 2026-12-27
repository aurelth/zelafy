using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetAdminCatalog;

/// <summary>O catálogo inteiro, para o painel do Admin.</summary>
public sealed record GetAdminCatalogQuery : IQuery<AdminCatalogView>;

internal sealed class GetAdminCatalogHandler(ICatalogRepository repository) : IQueryHandler<GetAdminCatalogQuery, AdminCatalogView>
{
    public async Task<Result<AdminCatalogView>> Handle(GetAdminCatalogQuery query, CancellationToken cancellationToken)
        => await repository.LoadAdminView(cancellationToken);
}
