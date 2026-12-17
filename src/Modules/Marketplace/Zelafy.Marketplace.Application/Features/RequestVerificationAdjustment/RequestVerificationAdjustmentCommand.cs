using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.RequestVerificationAdjustment;

/// <summary>
/// O Admin pede um ajuste nos documentos de uma pessoa que está em análise, com o motivo (obrigatório, até 300
/// caracteres, só texto). O <paramref name="ReviewerId"/> vem do token de acesso, já validado pela API. A pessoa lê o
/// motivo no Perfil e é avisada por SMS (o SMS não leva o motivo). Os erros são os da aprovação, mais
/// <c>marketplace.verification.note_invalid</c> (400) quando o motivo falta ou é inválido.
/// </summary>
public sealed record RequestVerificationAdjustmentCommand(Guid ReviewerId, Guid UserId, string? Note) : ICommand;
