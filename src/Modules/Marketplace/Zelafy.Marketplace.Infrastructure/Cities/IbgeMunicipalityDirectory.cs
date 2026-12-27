using System.Collections.Frozen;
using System.Globalization;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Infrastructure.Cities;

/// <summary>
/// Os 5.571 municípios da lista oficial do IBGE (API de localidades, lida em 2026-12-26), guardados dentro do próprio
/// programa: procurar não depende da rede nem de outro serviço estar no ar. Município novo é raro; quando houver, basta
/// trocar o arquivo <c>municipalities.csv</c> (código;nome;estado).
/// </summary>
internal sealed class IbgeMunicipalityDirectory : IMunicipalityDirectory
{
    private const string ResourceName = "Zelafy.Marketplace.Infrastructure.Cities.municipalities.csv";

    // Lida uma vez, na primeira busca, e nunca muda: 5 mil linhas curtas.
    private static readonly Lazy<Entry[]> Entries = new(Read);

    private static readonly Lazy<FrozenDictionary<int, Municipality>> ByCode =
        new(() => Entries.Value.ToFrozenDictionary(entry => entry.Municipality.IbgeCode, entry => entry.Municipality));

    // A chave leva o estado, e dois municípios do mesmo estado não têm o mesmo nome.
    private static readonly Lazy<FrozenDictionary<string, Municipality>> ByName =
        new(() => Entries.Value.ToFrozenDictionary(entry => entry.Key, entry => entry.Municipality, StringComparer.Ordinal));

    public Municipality? Find(int ibgeCode) => ByCode.Value.GetValueOrDefault(ibgeCode);

    public Municipality? Find(string name, string state) => ByName.Value.GetValueOrDefault(CatalogCodes.SlugOf($"{name} {state}"));

    public IReadOnlyList<Municipality> Search(string term, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        var wanted = CatalogCodes.SlugOf(term);
        if (wanted.Length == 0)
        {
            return [];
        }

        // A chave é "bom-jesus-sc": procurar nela acha pelo nome e pelo nome seguido do estado, sem acento nem caixa.
        return
        [
            .. Entries.Value
                .Where(entry => entry.Key.Contains(wanted, StringComparison.Ordinal))
                .OrderByDescending(entry => entry.Key.StartsWith(wanted, StringComparison.Ordinal))
                .ThenBy(entry => entry.Key, StringComparer.Ordinal)
                .Take(limit)
                .Select(entry => entry.Municipality),
        ];
    }

    private static Entry[] Read()
    {
        using var stream = typeof(IbgeMunicipalityDirectory).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"O recurso {ResourceName} não está no programa.");
        using var reader = new StreamReader(stream);

        return [.. reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Parse)];
    }

    private static Entry Parse(string line)
    {
        var fields = line.TrimEnd('\r').Split(';');
        var municipality = new Municipality(int.Parse(fields[0], CultureInfo.InvariantCulture), fields[1], fields[2]);
        return new Entry(CatalogCodes.SlugOf($"{municipality.Name} {municipality.State}"), municipality);
    }

    private sealed record Entry(string Key, Municipality Municipality);
}
