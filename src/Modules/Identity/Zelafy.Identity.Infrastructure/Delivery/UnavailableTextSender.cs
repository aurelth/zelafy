using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// O que vale enquanto nenhum provedor de SMS estiver configurado: o envio falha de forma explícita. Falhar fechado é de
/// propósito: nunca fingir que o aviso foi enviado (quem avisa tenta de novo depois, com limite).
/// </summary>
internal sealed class UnavailableTextSender(ILogger<UnavailableTextSender> logger) : ITextSender
{
    public Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken)
    {
        IdentityLog.NoTextProvider(logger);
        return Task.FromResult(Result.Failure(IdentityErrors.TextSendFailed));
    }
}
