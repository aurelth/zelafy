using FluentValidation;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.Logout;

/// <summary>Encerra a sessão: a família inteira do refresh token deixa de valer. Sempre dá certo, mesmo com token desconhecido.</summary>
public sealed record LogoutCommand(string RefreshToken) : ICommand;

internal sealed class LogoutValidator : AbstractValidator<LogoutCommand>
{
    public LogoutValidator()
    {
        RuleFor(command => command.RefreshToken).NotEmpty().MaximumLength(512);
    }
}
