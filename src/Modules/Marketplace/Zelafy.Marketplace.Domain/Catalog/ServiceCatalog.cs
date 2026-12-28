using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>
/// As categorias e os serviços, todos juntos, porque as regras são entre eles: nomes sem repetição, a ordem da Home e
/// "uma categoria só fica ligada com pelo menos um serviço ligado". Guarda o que nasceu e o que mudou
/// (<see cref="NewItems"/> e <see cref="ChangedItems"/>), para a persistência gravar só isso.
/// </summary>
public sealed class ServiceCatalog
{
    private readonly List<ServiceCategory> _categories;
    private readonly List<CatalogService> _services;
    private readonly HashSet<object> _new = [];
    private readonly HashSet<object> _changed = [];

    public ServiceCatalog(IEnumerable<ServiceCategory> categories, IEnumerable<CatalogService> services)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(services);

        _categories = [.. categories.OrderBy(category => category.Position).ThenBy(category => category.Code, StringComparer.Ordinal)];
        _services = [.. services.OrderBy(service => service.Position).ThenBy(service => service.Code, StringComparer.Ordinal)];
    }

    /// <summary>As categorias na ordem da Home, ligadas ou não.</summary>
    public IReadOnlyList<ServiceCategory> Categories => _categories.AsReadOnly();

    public IReadOnlyCollection<object> NewItems => _new;

    public IReadOnlyCollection<object> ChangedItems => _changed;

    /// <summary>Os serviços de uma categoria, na ordem, ligados ou não.</summary>
    public IEnumerable<CatalogService> ServicesOf(ServiceCategory category)
    {
        ArgumentNullException.ThrowIfNull(category);
        return _services.Where(service => service.CategoryCode == category.Code);
    }

    /// <summary>Se o serviço aparece para as pessoas: ele e a categoria dele estão ligados.</summary>
    public bool IsOffered(CatalogService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        return service.IsActive && _categories.Exists(category => category.Code == service.CategoryCode && category.IsActive);
    }

    /// <summary>O serviço daquele código e a categoria dele, se os dois estão ligados; senão, nulo.</summary>
    public (ServiceCategory Category, CatalogService Service)? FindOffered(string? code)
        => _services.Find(service => service.Code == code) is { } service && IsOffered(service)
            ? (_categories.Single(category => category.Code == service.CategoryCode), service)
            : null;

    /// <summary>Os serviços como opções do perfil do profissional, na ordem da tela (categoria por categoria).</summary>
    public IReadOnlyList<CatalogOption> ServiceOptions
        => [.. _categories.SelectMany(ServicesOf).Select(service => new CatalogOption(service.Code, IsOffered(service)))];

    /// <summary>Cria uma categoria, desligada e no fim da lista: ela só aparece depois de ter um serviço ligado e ser ligada.</summary>
    public Result<ServiceCategory> AddCategory(string? name, string? description, string? icon)
    {
        var details = CheckCategory(name, description, icon, except: null);
        if (details.IsFailure)
        {
            return Result.Failure<ServiceCategory>(details.Error);
        }

        var code = CatalogCodes.NewCode(string.Empty, details.Value.Name, [.. _categories.Select(category => category.Code)]);
        var created = ServiceCategory.New(code, details.Value, _categories.Count + 1);
        _categories.Add(created);
        _new.Add(created);
        return created;
    }

    public Result EditCategory(string code, string? name, string? description, string? icon)
    {
        var category = FindCategory(code);
        if (category is null)
        {
            return Result.Failure(MarketplaceErrors.CategoryNotFound);
        }

        var details = CheckCategory(name, description, icon, except: category);
        if (details.IsFailure)
        {
            return Result.Failure(details.Error);
        }

        category.Edit(details.Value);
        _changed.Add(category);
        return Result.Success();
    }

    /// <summary>Leva a categoria a outro lugar da Home (a partir de 1); as que estavam no caminho andam uma casa.</summary>
    public Result MoveCategory(string code, int position)
    {
        var category = FindCategory(code);
        if (category is null)
        {
            return Result.Failure(MarketplaceErrors.CategoryNotFound);
        }

        if (position < 1 || position > _categories.Count)
        {
            return Result.Failure(MarketplaceErrors.InvalidCategoryPosition);
        }

        _categories.Remove(category);
        _categories.Insert(position - 1, category);
        for (var index = 0; index < _categories.Count; index++)
        {
            if (_categories[index].Position != index + 1)
            {
                _categories[index].Position = index + 1;
                _changed.Add(_categories[index]);
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Liga ou desliga a categoria. Ligar exige um serviço ligado dentro dela; desligar não mexe nos serviços, que voltam
    /// como estavam quando ela for ligada de novo.
    /// </summary>
    public Result SetCategoryActive(string code, bool active)
    {
        var category = FindCategory(code);
        if (category is null)
        {
            return Result.Failure(MarketplaceErrors.CategoryNotFound);
        }

        if (active && !ServicesOf(category).Any(service => service.IsActive))
        {
            return Result.Failure(MarketplaceErrors.CategoryNeedsActiveService);
        }

        category.IsActive = active;
        _changed.Add(category);
        return Result.Success();
    }

    /// <summary>Cria um serviço, desligado e no fim da categoria.</summary>
    public Result<CatalogService> AddService(string categoryCode, string? name)
    {
        var category = FindCategory(categoryCode);
        if (category is null)
        {
            return Result.Failure<CatalogService>(MarketplaceErrors.CategoryNotFound);
        }

        var valid = CheckService(category.Code, name, except: null);
        if (valid.IsFailure)
        {
            return Result.Failure<CatalogService>(valid.Error);
        }

        var code = CatalogCodes.NewCode(category.Code + "-", valid.Value, [.. _services.Select(service => service.Code)]);
        var created = CatalogService.New(code, category.Code, valid.Value, ServicesOf(category).Count() + 1);
        _services.Add(created);
        _new.Add(created);
        return created;
    }

    public Result RenameService(string code, string? name)
    {
        var service = FindService(code);
        if (service is null)
        {
            return Result.Failure(MarketplaceErrors.ServiceNotFound);
        }

        var valid = CheckService(service.CategoryCode, name, except: service);
        if (valid.IsFailure)
        {
            return Result.Failure(valid.Error);
        }

        service.Name = valid.Value;
        _changed.Add(service);
        return Result.Success();
    }

    /// <summary>Liga ou desliga o serviço. Desligar o último serviço ligado desliga a categoria junto: ela ficaria vazia na Home.</summary>
    public Result SetServiceActive(string code, bool active)
    {
        var service = FindService(code);
        if (service is null)
        {
            return Result.Failure(MarketplaceErrors.ServiceNotFound);
        }

        service.IsActive = active;
        _changed.Add(service);

        var category = _categories.Single(candidate => candidate.Code == service.CategoryCode);
        if (category.IsActive && !ServicesOf(category).Any(sibling => sibling.IsActive))
        {
            category.IsActive = false;
            _changed.Add(category);
        }

        return Result.Success();
    }

    private ServiceCategory? FindCategory(string code) => _categories.Find(category => category.Code == code);

    private CatalogService? FindService(string code) => _services.Find(service => service.Code == code);

    private Result<CategoryDetails> CheckCategory(string? name, string? description, string? icon, ServiceCategory? except)
    {
        var details = ServiceCategory.CheckDetails(name, description, icon);

        return details.IsSuccess && IsTaken(details.Value.Name, _categories.Where(category => category != except).Select(category => category.Name))
            ? Result.Failure<CategoryDetails>(MarketplaceErrors.CategoryNameTaken)
            : details;
    }

    private Result<string> CheckService(string categoryCode, string? name, CatalogService? except)
    {
        var valid = CatalogService.CheckName(name);
        var siblings = _services.Where(service => service.CategoryCode == categoryCode && service != except).Select(service => service.Name);

        return valid.IsSuccess && IsTaken(valid.Value, siblings)
            ? Result.Failure<string>(MarketplaceErrors.ServiceNameTaken)
            : valid;
    }

    // Dois nomes que só diferem em acento, caixa ou pontuação confundem quem lê: contam como iguais.
    private static bool IsTaken(string name, IEnumerable<string> others)
    {
        var slug = CatalogCodes.SlugOf(name);
        return others.Any(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase)
            || (slug.Length > 0 && CatalogCodes.SlugOf(other) == slug));
    }
}
