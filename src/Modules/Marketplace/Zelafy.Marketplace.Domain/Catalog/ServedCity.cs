using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>Um município da lista oficial do IBGE: o código de 7 dígitos, o nome e a sigla do estado.</summary>
public sealed record Municipality(int IbgeCode, string Name, string State);

/// <summary>
/// Uma cidade que o Zelafy atende. O código do IBGE é o que liga a cidade ao CEP do cliente, sem depender de como o nome
/// foi escrito. Como no catálogo, desliga mas não se apaga.
/// </summary>
public sealed class ServedCity
{
    public const int MaxNameLength = 60;

    private ServedCity(string code, int ibgeCode, string name, string state, bool isActive, int position)
    {
        Code = code;
        IbgeCode = ibgeCode;
        Name = name;
        State = state;
        IsActive = isActive;
        Position = position;
    }

    public string Code { get; }

    public int IbgeCode { get; }

    public string Name { get; }

    /// <summary>A sigla do estado ("SC").</summary>
    public string State { get; }

    public bool IsActive { get; private set; }

    /// <summary>O lugar na lista, a partir de 1: as cidades aparecem na ordem em que entraram.</summary>
    public int Position { get; }

    /// <summary>
    /// Põe um município na lista, desligado. O código leva o estado ("brusque-sc"), porque há cidades de mesmo nome em
    /// estados diferentes. Recusa um que já esteja (<see cref="MarketplaceErrors.CityAlreadyServed"/>).
    /// </summary>
    public static Result<ServedCity> Add(Municipality municipality, IReadOnlyCollection<ServedCity> current)
    {
        ArgumentNullException.ThrowIfNull(municipality);
        ArgumentNullException.ThrowIfNull(current);

        if (current.Any(city => city.IbgeCode == municipality.IbgeCode))
        {
            return MarketplaceErrors.CityAlreadyServed;
        }

        var code = CatalogCodes.NewCode(string.Empty, $"{municipality.Name} {municipality.State}", [.. current.Select(city => city.Code)]);
        return New(code, municipality, current.Count + 1);
    }

    internal static ServedCity New(string code, Municipality municipality, int position)
        => new(code, municipality.IbgeCode, municipality.Name, municipality.State, isActive: false, position);

    public void SetActive(bool active) => IsActive = active;
}
