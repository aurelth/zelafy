using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Orders;

internal static class Places
{
    /// <summary>O lugar de um CEP (com ou sem hífen), com a cidade reconhecida na lista do IBGE. É o mesmo na Home e no envio do pedido.</summary>
    public static async Task<Result<PlaceOfPostalCode>> FindPlace(
        this IPostalCodeDirectory postalCodes,
        IMunicipalityDirectory municipalities,
        string? typed,
        CancellationToken cancellationToken)
    {
        if (Digits(typed) is not { } postalCode)
        {
            return MarketplaceErrors.InvalidPostalCode;
        }

        var lookup = await postalCodes.Find(postalCode, address => municipalities.Of(address) is not null, cancellationToken);
        if (lookup.Address is not { } address || municipalities.Of(address) is not { } municipality)
        {
            return lookup.Outcome == PostalCodeOutcome.NotFound ? MarketplaceErrors.PostalCodeNotFound : MarketplaceErrors.PostalCodeUnavailable;
        }

        return new PlaceOfPostalCode(postalCode, address.Street, address.Neighborhood, municipality.Name, municipality.State, municipality.IbgeCode);
    }

    // O código do IBGE, se veio, é exato; senão, vale o nome da cidade com o estado.
    private static Municipality? Of(this IMunicipalityDirectory municipalities, PostalCodeAddress address)
        => address.IbgeCode is { } code && municipalities.Find(code) is { } exact
            ? exact
            : municipalities.Find(address.City, address.State);

    private static string? Digits(string? postalCode)
    {
        var text = postalCode?.Trim() ?? string.Empty;
        if (text.Length == 9 && text[5] == '-')
        {
            text = text.Remove(5, 1);
        }

        return text.Length == 8 && text.All(char.IsAsciiDigit) ? text : null;
    }
}
