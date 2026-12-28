namespace Zelafy.Marketplace.Domain.Orders;

/// <summary>
/// Onde o serviço vai ser. A cidade é a da lista do IBGE. O endereço completo é da pessoa que pediu: os profissionais só
/// veem o bairro e a cidade até o pagamento.
/// </summary>
public sealed record OrderAddress(
    string PostalCode,
    string Street,
    string Number,
    string Complement,
    string Neighborhood,
    string City,
    string State,
    int IbgeCode)
{
    public const int MaxStreetLength = 120;

    public const int MaxNeighborhoodLength = 120;

    public const int MaxNumberLength = 10;

    public const int MaxComplementLength = 60;

    /// <summary>
    /// O endereço com o que a pessoa escreveu, ou nulo se falta algo. A rua e o bairro que o CEP já diz valem mais do que os
    /// escritos: estes só servem para o CEP único de uma cidade. O complemento é opcional (vazio, nunca nulo).
    /// </summary>
    public static OrderAddress? Create(PlaceOfPostalCode place, string? street, string? neighborhood, string? number, string? complement)
    {
        ArgumentNullException.ThrowIfNull(place);

        var validStreet = place.Street ?? PlainText.NormalizeLine(street, 2, MaxStreetLength);
        var validNeighborhood = place.Neighborhood ?? PlainText.NormalizeLine(neighborhood, 2, MaxNeighborhoodLength);
        var validNumber = PlainText.NormalizeLine(number, 1, MaxNumberLength);
        var validComplement = string.IsNullOrWhiteSpace(complement) ? string.Empty : PlainText.NormalizeLine(complement, 1, MaxComplementLength);

        return validStreet is null || validNeighborhood is null || validNumber is null || validComplement is null
            ? null
            : new OrderAddress(
                place.PostalCode, validStreet, validNumber, validComplement, validNeighborhood, place.City, place.State, place.IbgeCode);
    }
}

/// <summary>O que um CEP diz de um lugar. Rua e bairro são nulos no CEP único de uma cidade pequena.</summary>
public sealed record PlaceOfPostalCode(string PostalCode, string? Street, string? Neighborhood, string City, string State, int IbgeCode);
