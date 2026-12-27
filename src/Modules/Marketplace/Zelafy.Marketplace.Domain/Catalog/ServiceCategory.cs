using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>
/// Uma categoria da Home ("Ar-condicionado"), com os serviços dentro dela (<see cref="CatalogService"/>). Quem a muda é o
/// <see cref="ServiceCatalog"/>, que conhece as outras. Não existe apagar: desligada, ela some para os clientes e tudo o
/// que já aponta para ela continua valendo.
/// </summary>
public sealed class ServiceCategory
{
    public const int MinNameLength = 2;

    public const int MaxNameLength = 60;

    public const int MaxDescriptionLength = 140;

    private ServiceCategory(string code, string name, string description, string icon, bool isActive, int position)
    {
        Code = code;
        Name = name;
        Description = description;
        Icon = icon;
        IsActive = isActive;
        Position = position;
    }

    public string Code { get; }

    public string Name { get; private set; }

    /// <summary>A frase do cartão da Home.</summary>
    public string Description { get; private set; }

    /// <summary>Um dos <see cref="CatalogIcons.All"/>.</summary>
    public string Icon { get; private set; }

    /// <summary>Se aparece para os clientes e para quem quer atender.</summary>
    public bool IsActive { get; internal set; }

    /// <summary>O lugar na Home, a partir de 1.</summary>
    public int Position { get; internal set; }

    /// <summary>O nome, a descrição e o ícone já conferidos e normalizados, ou o erro do primeiro que não serve.</summary>
    public static Result<CategoryDetails> CheckDetails(string? name, string? description, string? icon)
    {
        if (PlainText.NormalizeLine(name, MinNameLength, MaxNameLength) is not { } validName)
        {
            return MarketplaceErrors.InvalidCategoryName;
        }

        if (PlainText.NormalizeLine(description, 1, MaxDescriptionLength) is not { } validDescription)
        {
            return MarketplaceErrors.InvalidCategoryDescription;
        }

        return icon is not null && CatalogIcons.All.Contains(icon)
            ? new CategoryDetails(validName, validDescription, icon)
            : MarketplaceErrors.InvalidCategoryIcon;
    }

    internal static ServiceCategory New(string code, CategoryDetails details, int position)
        => new(code, details.Name, details.Description, details.Icon, isActive: false, position);

    internal void Edit(CategoryDetails details)
    {
        Name = details.Name;
        Description = details.Description;
        Icon = details.Icon;
    }
}

/// <summary>O que o Admin escreve de uma categoria, já conferido (ver <see cref="ServiceCategory.CheckDetails"/>).</summary>
public sealed record CategoryDetails(string Name, string Description, string Icon);
