using FluentValidation;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.UploadVerificationDocument;

/// <summary>
/// Envia (ou troca) a foto de um dos quatro documentos da verificação. O <paramref name="UserId"/> vem do token de
/// acesso, já validado pela API. O <paramref name="FileName"/> é só o que a tela mostra: o tipo da foto vem dos
/// primeiros bytes do <paramref name="Content"/>, nunca do que o navegador diz. A resposta é a verificação como ficou.
/// </summary>
public sealed record UploadVerificationDocumentCommand(Guid UserId, string? Type, string? FileName, Stream Content)
    : ICommand<VerificationView>;

internal sealed class UploadVerificationDocumentValidator : AbstractValidator<UploadVerificationDocumentCommand>
{
    public UploadVerificationDocumentValidator()
    {
        RuleFor(command => command.Type).MustBeADocumentType();

        // O tamanho e o formato só se conhecem lendo o arquivo: ficam no handler. Aqui só vale ter um fluxo para ler.
        RuleFor(command => command.Content)
            .NotNull()
            .WithErrorCode(MarketplaceErrors.DocumentFormatInvalid.Code)
            .WithMessage(MarketplaceErrors.DocumentFormatInvalid.Description);
    }
}
