using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>Os erros do módulo, com códigos estáveis: o front-end decide pelo código, nunca pelo texto.</summary>
public static class MarketplaceErrors
{
    public static readonly Error InvalidServices =
        Error.Validation("marketplace.services.invalid", "Escolha pelo menos um dos serviços da lista.");

    public static readonly Error InvalidCities =
        Error.Validation("marketplace.cities.invalid", "Escolha pelo menos uma das cidades da lista.");

    public static readonly Error InvalidAbout =
        Error.Validation("marketplace.about.invalid", "Escreva até 300 caracteres, só com texto.");

    public static readonly Error ProfessionalProfileNotFound =
        Error.NotFound("marketplace.professional_profile.not_found", "O perfil de profissional ainda não foi preenchido.");
}
