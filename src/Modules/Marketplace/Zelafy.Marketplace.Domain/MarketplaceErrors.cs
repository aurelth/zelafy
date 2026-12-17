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

    public static readonly Error InvalidDocumentType =
        Error.Validation("marketplace.document.type_invalid", "Esse documento não está na lista.");

    public static readonly Error DocumentFormatInvalid =
        Error.Validation("marketplace.document.format_invalid", "Envie uma foto em JPG ou PNG.");

    public static readonly Error DocumentTooLarge =
        Error.Validation("marketplace.document.too_large", "A foto passa de 10 MB. Envie uma menor.");

    public static readonly Error DocumentsMissing =
        Error.Validation("marketplace.verification.documents_missing", "Envie os quatro documentos para mandar para análise.");

    public static readonly Error InvalidReviewNote =
        Error.Validation("marketplace.verification.note_invalid", "Escreva o motivo, com até 300 caracteres, só com texto.");

    public static readonly Error VerificationLocked =
        Error.Conflict("marketplace.verification.locked", "Os documentos não podem ser trocados agora: estão em análise ou já foram aprovados.");

    public static readonly Error VerificationNotInReview =
        Error.Conflict("marketplace.verification.not_in_review", "Só dá para decidir sobre documentos que estão em análise.");

    public static readonly Error CannotReviewOwnProfile =
        Error.Forbidden("marketplace.verification.own_profile", "Você não pode decidir sobre o seu próprio cadastro.");

    public static readonly Error InvalidVerificationStatus =
        Error.Validation("marketplace.verification.status_invalid", "Escolha um dos estados da lista: na fila, verificados ou com ajuste.");

    public static readonly Error VerificationNotFound =
        Error.NotFound("marketplace.verification.not_found", "Não encontramos esse cadastro.");

    public static readonly Error DocumentUnavailable =
        Error.NotFound("marketplace.verification.document_unavailable", "A foto não está disponível agora.");

    public static readonly Error ProfessionalProfileNotFound =
        Error.NotFound("marketplace.professional_profile.not_found", "O perfil de profissional ainda não foi preenchido.");
}
