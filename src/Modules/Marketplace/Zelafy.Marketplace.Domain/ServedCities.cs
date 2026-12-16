using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// As cidades de Santa Catarina em que o Zelafy começa, por um código estável (o nome com acento é do front-end).
/// A lista é fixa no código por enquanto e passa para o banco na etapa do catálogo, com as demais regiões.
/// </summary>
public static class ServedCities
{
    public const string Blumenau = "blumenau";

    public const string Florianopolis = "florianopolis";

    public const string BalnearioCamboriu = "balneario-camboriu";

    public const string Itapema = "itapema";

    public const string Joinville = "joinville";

    public const string Itajai = "itajai";

    /// <summary>Todas as cidades, na ordem em que a tela as mostra.</summary>
    public static IReadOnlyList<string> All { get; } =
        [Blumenau, Florianopolis, BalnearioCamboriu, Itapema, Joinville, Itajai];

    /// <summary>
    /// Confere a escolha da pessoa: ao menos um código da lista, nenhum que a lista não tenha. Devolve os escolhidos sem
    /// repetição e na ordem da lista, ou <see cref="MarketplaceErrors.InvalidCities"/>.
    /// </summary>
    public static Result<IReadOnlyList<string>> Choose(IEnumerable<string?>? requested)
        => CodeChoice.From(requested, All, MarketplaceErrors.InvalidCities);
}
