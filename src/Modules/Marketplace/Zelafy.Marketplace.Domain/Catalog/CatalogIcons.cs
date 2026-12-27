namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>Os ícones que uma categoria pode usar, pelo nome que o front-end dá a cada um (os desenhos moram lá).</summary>
public static class CatalogIcons
{
    public const int MaxLength = 30;

    public static IReadOnlyList<string> All { get; } =
    [
        "air-conditioner", "toolbox", "cleaning", "bolt", "faucet", "paint-roller",
        "leaf", "lock", "truck", "bricks", "window", "residence",
    ];
}
