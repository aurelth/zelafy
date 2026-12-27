using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O que o catálogo oferece ao profissional neste momento: os serviços e as cidades, ligados ou não, na ordem em que a
/// tela os mostra. Um serviço só conta como ligado se a categoria dele também estiver.
/// </summary>
public sealed record ProfileOptions(IReadOnlyList<CatalogOption> Services, IReadOnlyList<CatalogOption> Cities)
{
    /// <summary>Confere os serviços pedidos (ver <see cref="CodeChoice.From"/>), ou <see cref="MarketplaceErrors.InvalidServices"/>.</summary>
    public Result<IReadOnlyList<string>> ChooseServices(IEnumerable<string?>? requested, IReadOnlyList<string> held)
        => CodeChoice.From(requested, Services, held, MarketplaceErrors.InvalidServices);

    /// <summary>Confere as cidades pedidas (ver <see cref="CodeChoice.From"/>), ou <see cref="MarketplaceErrors.InvalidCities"/>.</summary>
    public Result<IReadOnlyList<string>> ChooseCities(IEnumerable<string?>? requested, IReadOnlyList<string> held)
        => CodeChoice.From(requested, Cities, held, MarketplaceErrors.InvalidCities);
}
