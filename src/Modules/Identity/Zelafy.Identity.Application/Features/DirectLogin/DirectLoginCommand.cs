using FluentValidation;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.DirectLogin;

/// <summary>
/// Entra só com o celular, sem código. Vale apenas onde <see cref="DirectLoginOptions"/> está ligada (o ambiente de
/// desenvolvimento). Se o celular ainda não tem conta, o primeiro login a cria.
/// </summary>
public sealed record DirectLoginCommand(string Phone) : ICommand<DirectLoginResult>;

public enum DirectLoginStatus
{
    /// <summary>A sessão foi aberta.</summary>
    Accepted,

    /// <summary>Esta conta não entra sem código: a tela pede o código por SMS, como nos outros ambientes.</summary>
    CodeRequired,
}

public sealed record DirectLoginResult(DirectLoginStatus Status, Session? Session);

internal sealed class DirectLoginValidator : AbstractValidator<DirectLoginCommand>
{
    public DirectLoginValidator()
    {
        RuleFor(command => command.Phone)
            .Must(phone => PhoneNumber.Create(phone).IsSuccess)
            .WithErrorCode(IdentityErrors.InvalidPhone.Code)
            .WithMessage(IdentityErrors.InvalidPhone.Description);
    }
}
