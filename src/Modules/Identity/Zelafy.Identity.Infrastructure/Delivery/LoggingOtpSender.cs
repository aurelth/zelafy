using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// O remetente de desenvolvimento: escreve o código no log em vez de mandar SMS, para dar para entrar sem provedor.
/// A configuração o recusa em produção.
/// </summary>
internal sealed class LoggingOtpSender(ILogger<LoggingOtpSender> logger) : IOtpSender
{
    public Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(code);

        IdentityLog.CodeLogged(logger, phone.Masked, code);
        return Task.FromResult(Result.Success());
    }
}
