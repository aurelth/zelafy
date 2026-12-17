using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// Manda o código de login por SMS pelo Brevo (o envio e as regras dele estão em <see cref="BrevoSmsClient"/>). Uma
/// tentativa só, sem repetição: repetir poderia gastar outro crédito e entregar dois códigos. Qualquer falha vira
/// <see cref="IdentityErrors.OtpSendFailed"/>; o pedido do código então desfaz o desafio e a pessoa pode tentar de novo.
/// O texto é ASCII e curto (um segmento só).
/// </summary>
internal sealed class BrevoOtpSender(
    IHttpClientFactory httpClients,
    IOptions<OtpInfrastructureOptions> options,
    ILogger<BrevoOtpSender> logger) : IOtpSender
{
    private readonly BrevoSmsClient _client = new(httpClients, options, logger);

    public async Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(code);

        if (!IsValidCode(code))
        {
            // Sem repetir o valor: o código é segredo.
            throw new ArgumentException("O código do SMS deve ter de 1 a 12 dígitos.", nameof(code));
        }

        var sent = await _client.Send(phone, $"Zelafy: seu codigo e {code}. Nao compartilhe com ninguem.", "codigo de login", cancellationToken);
        return sent ? Result.Success() : Result.Failure(IdentityErrors.OtpSendFailed);
    }

    private static bool IsValidCode(string code) => code.Length is >= 1 and <= 12 && code.All(char.IsAsciiDigit);
}
