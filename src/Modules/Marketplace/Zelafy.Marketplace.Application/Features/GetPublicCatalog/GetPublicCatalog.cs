using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetPublicCatalog;

/// <summary>O que o Zelafy oferece agora: é público, a Home o mostra a quem nem entrou.</summary>
public sealed record GetPublicCatalogQuery : IQuery<PublicCatalogView>;

/// <summary>Só o que está ligado, na ordem da tela. Uma categoria ligada tem sempre ao menos um serviço.</summary>
public sealed record PublicCatalogView(IReadOnlyList<PublicCategoryView> Categories, IReadOnlyList<PublicCityView> Cities);

public sealed record PublicCategoryView(string Code, string Name, string Description, string Icon, IReadOnlyList<PublicServiceView> Services);

public sealed record PublicServiceView(string Code, string Name);

public sealed record PublicCityView(string Code, string Name, string State);

internal sealed class GetPublicCatalogHandler(ICatalogRepository repository) : IQueryHandler<GetPublicCatalogQuery, PublicCatalogView>
{
    public async Task<Result<PublicCatalogView>> Handle(GetPublicCatalogQuery query, CancellationToken cancellationToken)
    {
        var catalog = await repository.LoadServices(cancellationToken);
        var cities = await repository.LoadCities(cancellationToken);

        return new PublicCatalogView(
            [.. catalog.Categories.Where(category => category.IsActive).Select(category => new PublicCategoryView(
                category.Code,
                category.Name,
                category.Description,
                category.Icon,
                [.. catalog.ServicesOf(category).Where(catalog.IsOffered).Select(service => new PublicServiceView(service.Code, service.Name))]))],
            [.. cities.Where(city => city.IsActive).Select(city => new PublicCityView(city.Code, city.Name, city.State))]);
    }
}
