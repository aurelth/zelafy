using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// O remetente de avisos de desenvolvimento: escreve o texto no log em vez de mandar SMS, para dar para ver o aviso sem
/// provedor. O texto de um aviso não leva código nem segredo. A configuração o recusa em produção.
/// </summary>
internal sealed class LoggingTextSender(ILogger<LoggingTextSender> logger) : ITextSender
{
    public Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(text);

        IdentityLog.TextLogged(logger, phone.Masked, text);
        return Task.FromResult(Result.Success());
    }
}
