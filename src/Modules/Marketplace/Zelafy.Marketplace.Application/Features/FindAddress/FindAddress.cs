using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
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
        var found = await postalCodes.FindPlace(municipalities, query.PostalCode, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<AddressView>(found.Error);
        }

        var place = found.Value;
        var served = await catalog.IsServed(place.IbgeCode, cancellationToken);
        return new AddressView(place.PostalCode, place.Street, place.Neighborhood, place.City, place.State, place.IbgeCode, served);
    }
}
