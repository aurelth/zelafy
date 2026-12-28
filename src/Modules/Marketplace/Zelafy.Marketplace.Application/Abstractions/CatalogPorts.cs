using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Application.Abstractions;

/// <summary>
/// O catálogo no banco: categorias, serviços, perguntas e cidades. São poucas dezenas de linhas, lidas inteiras. Grava na
/// hora, dentro da transação do comando, como os outros repositórios do módulo.
/// </summary>
public interface ICatalogRepository
{
    /// <summary>
    /// Faz os comandos que mudam o catálogo passarem um de cada vez até o fim da transação: as regras olham a lista
    /// inteira (nomes sem repetição, a ordem, o último serviço ligado), então não basta travar uma linha. Só vale dentro
    /// de uma transação.
    /// </summary>
    Task Lock(CancellationToken cancellationToken);

    Task<ServiceCatalog> LoadServices(CancellationToken cancellationToken);

    /// <summary>Todas as perguntas, as de cada serviço e as de todos, na ordem de cada lista.</summary>
    Task<IReadOnlyList<CatalogQuestion>> LoadQuestions(CancellationToken cancellationToken);

    /// <summary>As cidades, ligadas ou não, na ordem da lista.</summary>
    Task<IReadOnlyList<ServedCity>> LoadCities(CancellationToken cancellationToken);

    /// <summary>Quantos profissionais escolheram cada categoria e cidade, e quantas pessoas esperam por cada cidade.</summary>
    Task<CatalogUsage> CountUsage(CancellationToken cancellationToken);

    /// <summary>Grava o que nasceu e o que mudou nas categorias e nos serviços.</summary>
    Task Save(ServiceCatalog catalog, CancellationToken cancellationToken);

    /// <summary>Troca a lista inteira de perguntas de um serviço ou, sem serviço, a de todos.</summary>
    Task ReplaceQuestions(string? serviceCode, IReadOnlyList<CatalogQuestion> questions, CancellationToken cancellationToken);

    Task AddCity(ServedCity city, CancellationToken cancellationToken);

    Task UpdateCity(ServedCity city, CancellationToken cancellationToken);
}

/// <summary>
/// Quantos profissionais escolheram cada item, pelo código, e quantas pessoas estão na lista de espera de cada cidade, pelo
/// código do IBGE (<paramref name="Waiting"/>); o que ninguém escolheu fica de fora.
/// </summary>
public sealed record CatalogUsage(
    IReadOnlyDictionary<string, int> Categories,
    IReadOnlyDictionary<string, int> Cities,
    IReadOnlyDictionary<int, int> Waiting);

/// <summary>A lista oficial de municípios do IBGE.</summary>
public interface IMunicipalityDirectory
{
    /// <summary>O município daquele código, ou nulo se ele não existe.</summary>
    Municipality? Find(int ibgeCode);

    /// <summary>O município daquele nome naquele estado, sem ligar para acento, caixa nem pontuação, ou nulo.</summary>
    Municipality? Find(string name, string state);

    /// <summary>
    /// Os municípios com aquele texto no nome, sem ligar para acento nem caixa, até o limite: primeiro os que começam com
    /// ele. O texto pode terminar com a sigla do estado ("Bom Jesus SC").
    /// </summary>
    IReadOnlyList<Municipality> Search(string term, int limit);
}

internal static class CatalogReading
{
    /// <summary>O que o profissional pode escolher agora (ver <see cref="ProfileOptions"/>).</summary>
    public static async Task<ProfileOptions> LoadProfileOptions(this ICatalogRepository catalog, CancellationToken cancellationToken)
    {
        var services = await catalog.LoadServices(cancellationToken);
        var cities = await catalog.LoadCities(cancellationToken);
        return new ProfileOptions(services.ServiceOptions, [.. cities.Select(city => new CatalogOption(city.Code, city.IsActive))]);
    }

    /// <summary>O Zelafy atende aquele município agora (está na lista de cidades e ligado).</summary>
    public static async Task<bool> IsServed(this ICatalogRepository catalog, int ibgeCode, CancellationToken cancellationToken)
        => (await catalog.LoadCities(cancellationToken)).Any(city => city.IbgeCode == ibgeCode && city.IsActive);
}
