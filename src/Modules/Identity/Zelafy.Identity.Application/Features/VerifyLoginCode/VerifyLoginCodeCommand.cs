using FluentValidation;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.VerifyLoginCode;

/// <summary>Confirma o código recebido por SMS. Se o celular ainda não tem conta, o primeiro login a cria.</summary>
public sealed record VerifyLoginCodeCommand(string Phone, string Code) : ICommand<LoginCodeVerification>;

public enum LoginCodeVerificationStatus
{
    /// <summary>O código confere: a sessão foi aberta.</summary>
    Accepted,

    /// <summary>O código não confere e ainda há tentativas.</summary>
    Rejected,

    /// <summary>Não há código válido: expirou, já foi usado ou nunca foi pedido.</summary>
    Expired,

    /// <summary>As tentativas acabaram e o celular está em pausa.</summary>
    Locked,
}

/// <summary>
/// O resultado da confirmação. Código errado e bloqueio são respostas normais, não falhas, de propósito: uma falha
/// desfaz a transação do comando, e a tentativa errada precisa ficar registrada para o limite valer.
/// </summary>
public sealed record LoginCodeVerification(
    LoginCodeVerificationStatus Status,
    int AttemptsLeft,
    int RetryAfterSeconds,
    Session? Session);

internal sealed class VerifyLoginCodeValidator : AbstractValidator<VerifyLoginCodeCommand>
{
    public VerifyLoginCodeValidator(IOptions<OtpOptions> options)
    {
        RuleFor(command => command.Phone)
            .Must(phone => PhoneNumber.Create(phone).IsSuccess)
            .WithErrorCode(IdentityErrors.InvalidPhone.Code)
            .WithMessage(IdentityErrors.InvalidPhone.Description);

        RuleFor(command => command.Code)
            .Must(code => IsDigitsOfLength(code, options.Value.CodeLength))
            .WithErrorCode("identity.code.invalid")
            .WithMessage($"O código tem {options.Value.CodeLength} números.");
    }

    private static bool IsDigitsOfLength(string? code, int length)
        => code is not null && code.Length == length && code.All(char.IsAsciiDigit);
}
