using FluentValidation;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.UpdateProfile;

/// <summary>
/// Troca o nome de quem já concluiu o cadastro. O <paramref name="UserId"/> vem do token de acesso, já validado pela
/// API. A resposta é a pessoa como ela passa a ser vista; não há token novo, porque o token de acesso não leva o nome.
/// </summary>
public sealed record UpdateProfileCommand(Guid UserId, string Name) : ICommand<CurrentUser>;

internal sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => PersonName.Create(name).IsSuccess)
            .WithErrorCode(IdentityErrors.InvalidName.Code)
            .WithMessage(IdentityErrors.InvalidName.Description);
    }
}
