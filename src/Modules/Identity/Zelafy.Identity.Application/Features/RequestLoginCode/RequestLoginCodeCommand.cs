using FluentValidation;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.RequestLoginCode;

/// <summary>Pede um código de login por SMS. Serve para entrar e para criar a conta: a resposta é a mesma nos dois casos.</summary>
public sealed record RequestLoginCodeCommand(string Phone) : ICommand<LoginCodeRequest>;

public enum LoginCodeRequestStatus
{
    /// <summary>O código foi enviado.</summary>
    Sent,

    /// <summary>Já foi enviado um código há pouco: espere para pedir outro.</summary>
    WaitToResend,

    /// <summary>O celular já pediu códigos demais na última hora.</summary>
    TooManyRequests,

    /// <summary>O celular está em pausa por tentativas erradas.</summary>
    Locked,

    /// <summary>O sistema já enviou SMS demais na última hora: nenhum celular recebe código até abrir vaga.</summary>
    HourlySmsLimitReached,

    /// <summary>O sistema já enviou SMS demais nas últimas 24 horas: nenhum celular recebe código até abrir vaga.</summary>
    DailySmsLimitReached,

    /// <summary>Há outros envios em andamento e a vez não chegou a tempo: vale tentar de novo em instantes.</summary>
    SmsBusy,
}

/// <summary>
/// O resultado do pedido. Esperar, pedir demais e estar em pausa são respostas normais (não falhas): a tela precisa
/// do tempo de espera para mostrar a contagem. Os três estados de teto de SMS (hora, dia e ocupado) valem para o sistema
/// inteiro, não para o celular. <paramref name="RequestsLeft"/> vale só quando o código foi enviado:
/// quantos pedidos ainda cabem na hora, para a tela dizer "você pode pedir mais N códigos" sem cravar o limite.
/// </summary>
public sealed record LoginCodeRequest(
    LoginCodeRequestStatus Status,
    int RetryAfterSeconds,
    string MaskedPhone,
    int RequestsLeft = 0);

internal sealed class RequestLoginCodeValidator : AbstractValidator<RequestLoginCodeCommand>
{
    public RequestLoginCodeValidator()
    {
        RuleFor(command => command.Phone)
            .Must(phone => PhoneNumber.Create(phone).IsSuccess)
            .WithErrorCode(IdentityErrors.InvalidPhone.Code)
            .WithMessage(IdentityErrors.InvalidPhone.Description);
    }
}
