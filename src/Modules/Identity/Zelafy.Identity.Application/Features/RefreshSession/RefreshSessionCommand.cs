using FluentValidation;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.RefreshSession;

/// <summary>Troca o refresh token por um par novo de tokens. O token antigo deixa de valer.</summary>
public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<SessionRefresh>;

public enum SessionRefreshStatus
{
    Refreshed,

    /// <summary>O token não vale: não existe, expirou, foi revogado ou já tinha sido trocado.</summary>
    Rejected,
}

/// <summary>
/// O resultado da troca. Rejeitar é uma resposta normal, não uma falha, de propósito: quando um token já trocado
/// reaparece, a família inteira é revogada, e uma falha desfaria essa revogação junto com a transação.
/// </summary>
public sealed record SessionRefresh(SessionRefreshStatus Status, SessionTokens? Tokens);

internal sealed class RefreshSessionValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionValidator()
    {
        RuleFor(command => command.RefreshToken).NotEmpty().MaximumLength(512);
    }
}
