using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// Os serviços que o profissional pode escolher atender, por um código estável em inglês (o texto que a pessoa lê é do
/// front-end). A lista é fixa no código por enquanto, a mesma seis da Home; ela passa para o banco, mantida pelo Admin,
/// na etapa do catálogo. Os códigos já gravados continuam valendo quando isso acontecer.
/// </summary>
public static class OfferedServices
{
    public const string AirConditioning = "air-conditioning";

    public const string GeneralRepairs = "general-repairs";

    public const string Cleaning = "cleaning";

    public const string Electrical = "electrical";

    public const string Plumbing = "plumbing";

    public const string Painting = "painting";

    /// <summary>Todos os serviços, na ordem em que a tela os mostra.</summary>
    public static IReadOnlyList<string> All { get; } =
        [AirConditioning, GeneralRepairs, Cleaning, Electrical, Plumbing, Painting];

    /// <summary>
    /// Confere a escolha da pessoa: ao menos um código da lista, nenhum que a lista não tenha. Devolve os escolhidos sem
    /// repetição e na ordem da lista, ou <see cref="MarketplaceErrors.InvalidServices"/>.
    /// </summary>
    public static Result<IReadOnlyList<string>> Choose(IEnumerable<string?>? requested)
        => CodeChoice.From(requested, All, MarketplaceErrors.InvalidServices);
}
