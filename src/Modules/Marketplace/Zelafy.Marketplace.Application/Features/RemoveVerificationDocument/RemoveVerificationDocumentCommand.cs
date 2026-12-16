using FluentValidation;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;

/// <summary>
/// Tira da verificação a foto de um dos documentos (o "X" da tela). Tirar o que não foi enviado não é erro: a
/// resposta é a verificação como ficou. O <paramref name="UserId"/> vem do token de acesso, já validado pela API.
/// </summary>
public sealed record RemoveVerificationDocumentCommand(Guid UserId, string? Type) : ICommand<VerificationView>;

internal sealed class RemoveVerificationDocumentValidator : AbstractValidator<RemoveVerificationDocumentCommand>
{
    public RemoveVerificationDocumentValidator()
    {
        RuleFor(command => command.Type).MustBeADocumentType();
    }
}
