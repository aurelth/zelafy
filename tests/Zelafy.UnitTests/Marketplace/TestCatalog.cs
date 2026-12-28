using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Um catálogo curto, com códigos simples, para os testes que só precisam que haja o que escolher.</summary>
internal static class TestCatalog
{
    public static readonly string[] ServiceCodes = ["air-conditioning", "general-repairs", "cleaning", "electrical", "plumbing", "painting"];

    public static readonly string[] CityCodes = ["blumenau", "florianopolis", "balneario-camboriu", "itapema", "joinville", "itajai"];

    /// <summary>Tudo ligado.</summary>
    public static ProfileOptions Options { get; } = new(
        [.. ServiceCodes.Select(code => new CatalogOption(code, true))],
        [.. CityCodes.Select(code => new CatalogOption(code, true))]);

    /// <summary>Os mesmos códigos em um repositório: uma categoria ("all") com os seis serviços e as seis cidades, tudo ligado.</summary>
    public static InMemoryCatalog Loaded()
    {
        var catalog = new InMemoryCatalog();
        catalog.Categories.Add(ACategory("all", active: true));
        catalog.Services.AddRange(ServiceCodes.Select((code, index) => AService(code, "all", active: true, position: index + 1)));
        foreach (var code in CityCodes)
        {
            var city = ServedCity.New(code, new Municipality(4_200_000 + catalog.Cities.Count, code, "SC"), catalog.Cities.Count + 1);
            city.SetActive(true);
            catalog.Cities.Add(city);
        }

        return catalog;
    }

    public static ServiceCategory ACategory(string code, bool active = false, int position = 1, string? name = null)
    {
        var category = ServiceCategory.New(code, new CategoryDetails(name ?? $"Categoria {code}", "Descrição.", "leaf"), position);
        category.IsActive = active;
        return category;
    }

    public static CatalogService AService(string code, string categoryCode, bool active = false, int position = 1, string? name = null)
    {
        var service = CatalogService.New(code, categoryCode, name ?? $"Serviço {code}", position);
        service.IsActive = active;
        return service;
    }
}

/// <summary>O catálogo em memória, com o registro do que foi pedido e em que ordem.</summary>
internal sealed class InMemoryCatalog : ICatalogRepository
{
    public List<ServiceCategory> Categories { get; } = [];

    public List<CatalogService> Services { get; } = [];

    public List<CatalogQuestion> Questions { get; } = [];

    public List<ServedCity> Cities { get; } = [];

    public CatalogUsage Usage { get; set; } = new(new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<int, int>());

    public List<string> Calls { get; } = [];

    public Task Lock(CancellationToken cancellationToken) => Note("lock");

    public Task<ServiceCatalog> LoadServices(CancellationToken cancellationToken)
        => Task.FromResult(new ServiceCatalog(Categories, Services));

    public Task<IReadOnlyList<CatalogQuestion>> LoadQuestions(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<CatalogQuestion>>([.. Questions.OrderBy(question => question.Position)]);

    public Task<IReadOnlyList<ServedCity>> LoadCities(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ServedCity>>([.. Cities]);

    public Task<CatalogUsage> CountUsage(CancellationToken cancellationToken) => Task.FromResult(Usage);

    public Task Save(ServiceCatalog catalog, CancellationToken cancellationToken)
    {
        Categories.AddRange(catalog.NewItems.OfType<ServiceCategory>());
        Services.AddRange(catalog.NewItems.OfType<CatalogService>());
        return Note("save");
    }

    public Task ReplaceQuestions(string? serviceCode, IReadOnlyList<CatalogQuestion> questions, CancellationToken cancellationToken)
    {
        Questions.RemoveAll(question => question.ServiceCode == serviceCode);
        Questions.AddRange(questions);
        return Note("questions");
    }

    public Task AddCity(ServedCity city, CancellationToken cancellationToken)
    {
        Cities.Add(city);
        return Note("add-city");
    }

    public Task UpdateCity(ServedCity city, CancellationToken cancellationToken) => Note("update-city");

    private Task Note(string call)
    {
        Calls.Add(call);
        return Task.CompletedTask;
    }
}
