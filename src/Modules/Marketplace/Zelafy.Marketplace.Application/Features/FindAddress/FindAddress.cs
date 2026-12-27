using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.FindAddress;

/// <summary>O endereço de um CEP (com ou sem hífen) e se o Zelafy atende a cidade dele. Aberta a todos.</summary>
public sealed record FindAddressQuery(string? PostalCode) : IQuery<AddressView>;

/// <summary>
/// O endereço para a tela. A cidade vem com o nome e o código da lista do IBGE, seja qual for o serviço que respondeu; rua
/// e bairro são nulos no CEP único de uma cidade pequena. <c>Served</c> diz se a cidade está ligada no painel agora.
/// </summary>
public sealed record AddressView(string PostalCode, string? Street, string? Neighborhood, string City, string State, int IbgeCode, bool Served);

internal sealed class FindAddressHandler(IPostalCodeDirectory postalCodes, IMunicipalityDirectory municipalities, ICatalogRepository catalog)
    : IQueryHandler<FindAddressQuery, AddressView>
{
    public async Task<Result<AddressView>> Handle(FindAddressQuery query, CancellationToken cancellationToken)
    {
        if (Digits(query.PostalCode) is not { } postalCode)
        {
            return Result.Failure<AddressView>(MarketplaceErrors.InvalidPostalCode);
        }

        var lookup = await postalCodes.Find(postalCode, address => MunicipalityOf(address) is not null, cancellationToken);
        if (lookup.Address is not { } address || MunicipalityOf(address) is not { } municipality)
        {
            return Result.Failure<AddressView>(lookup.Outcome == PostalCodeOutcome.NotFound
                ? MarketplaceErrors.PostalCodeNotFound
                : MarketplaceErrors.PostalCodeUnavailable);
        }

        var served = await catalog.IsServed(municipality.IbgeCode, cancellationToken);
        return new AddressView(postalCode, address.Street, address.Neighborhood, municipality.Name, municipality.State, municipality.IbgeCode, served);
    }

    // O código do IBGE, se veio, é exato; senão, vale o nome da cidade com o estado.
    private Municipality? MunicipalityOf(PostalCodeAddress address)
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
