using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SearchMunicipalities;

/// <summary>
/// Procura um município para pôr na lista de cidades. Com menos de duas letras não há o que procurar, e a resposta é
/// vazia. Os que já estão na lista não aparecem.
/// </summary>
public sealed record SearchMunicipalitiesQuery(string? Term) : IQuery<IReadOnlyList<MunicipalityView>>;

public sealed record MunicipalityView(int IbgeCode, string Name, string State);

internal sealed class SearchMunicipalitiesHandler(IMunicipalityDirectory directory, ICatalogRepository repository)
    : IQueryHandler<SearchMunicipalitiesQuery, IReadOnlyList<MunicipalityView>>
{
    internal const int MinTermLength = 2;

    internal const int MaxTermLength = 60;

    internal const int MaxResults = 8;

    public async Task<Result<IReadOnlyList<MunicipalityView>>> Handle(SearchMunicipalitiesQuery query, CancellationToken cancellationToken)
    {
        var term = query.Term?.Trim() ?? string.Empty;
        if (term.Length is < MinTermLength or > MaxTermLength)
        {
            return Result.Success<IReadOnlyList<MunicipalityView>>([]);
        }

        // Pede a mais que o limite o tanto de cidades que podem sair por já estarem na lista.
        var served = (await repository.LoadCities(cancellationToken)).Select(city => city.IbgeCode).ToHashSet();
        var found = directory.Search(term, MaxResults + served.Count)
            .Where(municipality => !served.Contains(municipality.IbgeCode))
            .Take(MaxResults);

        return Result.Success<IReadOnlyList<MunicipalityView>>(
            [.. found.Select(municipality => new MunicipalityView(municipality.IbgeCode, municipality.Name, municipality.State))]);
    }
}
