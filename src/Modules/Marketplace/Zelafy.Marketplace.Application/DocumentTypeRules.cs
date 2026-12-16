using FluentValidation;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application;

internal static class DocumentTypeRules
{
    /// <summary>O tipo do documento precisa ser um dos quatro códigos da lista, escrito exatamente assim.</summary>
    public static IRuleBuilderOptions<T, string?> MustBeADocumentType<T>(this IRuleBuilder<T, string?> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(type => DocumentTypes.Parse(type).IsSuccess)
            .WithErrorCode(MarketplaceErrors.InvalidDocumentType.Code)
            .WithMessage(MarketplaceErrors.InvalidDocumentType.Description);
    }
}
