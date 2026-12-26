using FluentValidation;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.SetProfilePhoto;

/// <summary>
/// Põe (ou troca) a foto de perfil da própria pessoa. O <paramref name="UserId"/> vem do token de acesso, já validado
/// pela API. O <paramref name="Content"/> é a foto já recortada pela tela; o servidor a confere e a limpa de novo (ver
/// <see cref="ProfilePhotoImage"/>). A resposta é a pessoa como ela passa a ser vista.
/// </summary>
public sealed record SetProfilePhotoCommand(Guid UserId, Stream Content) : ICommand<CurrentUser>;

internal sealed class SetProfilePhotoValidator : AbstractValidator<SetProfilePhotoCommand>
{
    public SetProfilePhotoValidator()
    {
        // O tamanho e o formato só se conhecem lendo o arquivo: ficam no handler. Aqui só vale ter um fluxo para ler.
        RuleFor(command => command.Content)
            .NotNull()
            .WithErrorCode(IdentityErrors.PhotoFormatInvalid.Code)
            .WithMessage(IdentityErrors.PhotoFormatInvalid.Description);
    }
}
