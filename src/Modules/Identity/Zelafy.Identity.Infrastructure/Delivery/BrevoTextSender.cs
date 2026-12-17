using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// Manda um aviso por SMS pelo Brevo (o envio e as regras dele estão em <see cref="BrevoSmsClient"/>), com a mesma chave e
/// o mesmo remetente do código de login. Uma tentativa só: quem quer repetir decide por conta própria. Qualquer falha
/// vira <see cref="IdentityErrors.TextSendFailed"/>; o motivo vai só para o log.
/// </summary>
internal sealed class BrevoTextSender(
    IHttpClientFactory httpClients,
    IOptions<OtpInfrastructureOptions> options,
    ILogger<BrevoTextSender> logger) : ITextSender
{
    private readonly BrevoSmsClient _client = new(httpClients, options, logger);

    public async Task<Result> Send(PhoneNumber phone, string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(text);

        var sent = await _client.Send(phone, text, "aviso", cancellationToken);
        return sent ? Result.Success() : Result.Failure(IdentityErrors.TextSendFailed);
    }
}
