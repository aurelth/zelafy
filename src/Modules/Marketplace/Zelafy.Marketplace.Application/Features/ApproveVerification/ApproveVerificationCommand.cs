using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.ApproveVerification;

/// <summary>
/// O Admin aprova o cadastro de uma pessoa que está em análise. O <paramref name="ReviewerId"/> vem do token de acesso,
/// já validado pela API; fica registrado como quem decidiu. O aviso por SMS à pessoa nasce na mesma transação e é
/// enviado depois. Quem decide sobre o próprio cadastro recebe <c>marketplace.verification.own_profile</c> (403); um
/// cadastro que não está em análise, <c>marketplace.verification.not_in_review</c> (409).
/// </summary>
public sealed record ApproveVerificationCommand(Guid ReviewerId, Guid UserId) : ICommand;
