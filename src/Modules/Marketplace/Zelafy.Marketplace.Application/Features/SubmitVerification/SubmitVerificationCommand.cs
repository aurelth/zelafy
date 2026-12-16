using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.SubmitVerification;

/// <summary>
/// Manda os documentos para análise (o "Enviar para análise" da tela). Só vale com os quatro enviados e com a
/// verificação ainda aberta para troca. O <paramref name="UserId"/> vem do token de acesso, já validado pela API. A
/// resposta é a verificação como ficou (em análise).
/// </summary>
public sealed record SubmitVerificationCommand(Guid UserId) : ICommand<VerificationView>;
