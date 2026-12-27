using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>
/// Um serviço dentro de uma categoria ("Instalação", em "Ar-condicionado"): é o que o profissional diz que faz e o que o
/// cliente pede. As perguntas dele são <see cref="CatalogQuestion"/>. Como a categoria, desliga mas não se apaga.
/// </summary>
public sealed class CatalogService
{
    public const int MinNameLength = 2;

    public const int MaxNameLength = 60;

    private CatalogService(string code, string categoryCode, string name, bool isActive, int position)
    {
        Code = code;
        CategoryCode = categoryCode;
        Name = name;
        IsActive = isActive;
        Position = position;
    }

    public string Code { get; }

    public string CategoryCode { get; }

    public string Name { get; internal set; }

    /// <summary>Se está ligado. Só aparece para as pessoas se a categoria também estiver (<see cref="ServiceCatalog.IsOffered"/>).</summary>
    public bool IsActive { get; internal set; }

    /// <summary>O lugar dentro da categoria, a partir de 1.</summary>
    public int Position { get; }

    /// <summary>O nome já normalizado, ou <see cref="MarketplaceErrors.InvalidServiceName"/>.</summary>
    public static Result<string> CheckName(string? name)
        => PlainText.NormalizeLine(name, MinNameLength, MaxNameLength) is { } valid
            ? Result.Success(valid)
            : Result.Failure<string>(MarketplaceErrors.InvalidServiceName);

    internal static CatalogService New(string code, string categoryCode, string name, int position)
        => new(code, categoryCode, name, isActive: false, position);
}
