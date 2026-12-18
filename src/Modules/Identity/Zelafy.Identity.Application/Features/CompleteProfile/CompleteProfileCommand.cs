using FluentValidation;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.CompleteProfile;

/// <summary>
/// Conclui o cadastro de quem acabou de entrar. O <paramref name="UserId"/> vem do token de acesso, já validado pela
/// API; o <paramref name="Role"/> é o código do papel ("client" ou "professional") com que a pessoa quer começar. O
/// <paramref name="AcceptedTerms"/> diz que a pessoa marcou o aceite dos Termos de Uso e da Política de Privacidade:
/// sem ele o cadastro não conclui, e a versão que fica gravada é a em vigor na configuração (<see cref="TermsOptions"/>).
/// </summary>
public sealed record CompleteProfileCommand(Guid UserId, string Name, string Role, bool AcceptedTerms) : ICommand<CompletedProfile>;

/// <summary>
/// O cadastro concluído: a pessoa como ela passa a ser vista e um token de acesso novo. O token anterior foi emitido
/// quando ainda não havia papéis, então a sessão precisa de um que os leve; o refresh token não muda.
/// </summary>
public sealed record CompletedProfile(CurrentUser User, string AccessToken, DateTimeOffset AccessTokenExpiresAt);

internal sealed class CompleteProfileValidator : AbstractValidator<CompleteProfileCommand>
{
    public CompleteProfileValidator()
    {
        RuleFor(command => command.Name)
            .Must(name => PersonName.Create(name).IsSuccess)
            .WithErrorCode(IdentityErrors.InvalidName.Code)
            .WithMessage(IdentityErrors.InvalidName.Description);

        RuleFor(command => command.Role)
            .Must(role => UserRoles.TryParse(role, out _))
            .WithErrorCode(IdentityErrors.InvalidRole.Code)
            .WithMessage(IdentityErrors.InvalidRole.Description);

        RuleFor(command => command.AcceptedTerms)
            .Equal(true)
            .WithErrorCode(IdentityErrors.TermsNotAccepted.Code)
            .WithMessage(IdentityErrors.TermsNotAccepted.Description);
    }
}
