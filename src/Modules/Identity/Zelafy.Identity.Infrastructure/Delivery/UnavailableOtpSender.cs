using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// O que vale enquanto nenhum provedor de SMS estiver configurado: o envio falha de forma explícita (e o pedido do
/// código desfaz o desafio). Falhar fechado é de propósito: nunca fingir que o código foi enviado.
/// </summary>
internal sealed class UnavailableOtpSender(ILogger<UnavailableOtpSender> logger) : IOtpSender
{
    public Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        IdentityLog.NoProvider(logger);
        return Task.FromResult(Result.Failure(IdentityErrors.OtpSendFailed));
    }
}
