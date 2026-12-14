using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// Manda o código de login por SMS pela API de SMS transacional do Brevo. Regras deste envio, todas de propósito:
/// <list type="bullet">
/// <item>Uma tentativa só, sem repetição automática: repetir poderia gastar outro crédito e entregar dois códigos.</item>
/// <item>Qualquer resposta que não seja de sucesso, o prazo vencido ou uma falha de rede vira
/// <see cref="IdentityErrors.OtpSendFailed"/>; o pedido do código então desfaz o desafio e a pessoa pode tentar de novo.</item>
/// <item>O cancelamento de quem chamou NÃO é falha de envio: é relançado.</item>
/// <item>O log leva só o status, a duração e o <c>messageId</c> do Brevo. Nunca o código, o celular, o texto do SMS,
/// a chave da API nem o corpo da resposta de erro.</item>
/// <item>O texto é ASCII e curto (um segmento só): sem acento, para as operadoras não o trocarem nem o dividirem.</item>
/// </list>
/// </summary>
internal sealed class BrevoOtpSender(
    IHttpClientFactory httpClients,
    IOptions<OtpInfrastructureOptions> options,
    ILogger<BrevoOtpSender> logger) : IOtpSender
{
    public const string HttpClientName = "brevo-sms";

    public static readonly Uri BaseAddress = new("https://api.brevo.com/");

    internal const string SendPath = "v3/transactionalSMS/send";

    internal const string ApiKeyHeader = "api-key";

    /// <summary>O Brevo só devolve o identificador da mensagem; mais do que isso no corpo não é lido.</summary>
    private const int MaximumResponseBytes = 4096;

    private const string NotInformed = "(não informado)";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<Result> Send(PhoneNumber phone, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(code);

        if (!IsValidCode(code))
        {
            // Sem repetir o valor: o código é segredo.
            throw new ArgumentException("O código do SMS deve ter de 1 a 12 dígitos.", nameof(code));
        }

        var brevo = options.Value.Brevo;
        using var request = BuildRequest(brevo, phone, code);
        using var client = httpClients.CreateClient(HttpClientName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(brevo.Timeout);
        var started = Stopwatch.GetTimestamp();

        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            var elapsed = ElapsedMs(started);

            if (!response.IsSuccessStatusCode)
            {
                IdentityLog.SmsRejected(logger, (int)response.StatusCode, elapsed);
                return Result.Failure(IdentityErrors.OtpSendFailed);
            }

            // O SMS já foi aceito: nada que aconteça ao ler o corpo muda isso.
            IdentityLog.SmsAccepted(logger, (int)response.StatusCode, elapsed, await ReadMessageId(response, deadline.Token));
            return Result.Success();
        }
        catch (HttpRequestException exception)
        {
            // Só o tipo da falha vai para o log: a mensagem da exceção pode trazer detalhes do endereço.
            IdentityLog.SmsUnreachable(logger, exception.HttpRequestError.ToString(), ElapsedMs(started));
            return Result.Failure(IdentityErrors.OtpSendFailed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            IdentityLog.SmsUnreachable(logger, "timeout", ElapsedMs(started));
            return Result.Failure(IdentityErrors.OtpSendFailed);
        }
    }

    private static bool IsValidCode(string code) => code.Length is >= 1 and <= 12 && code.All(char.IsAsciiDigit);

    private static long ElapsedMs(long started) => (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    private static HttpRequestMessage BuildRequest(BrevoSmsOptions brevo, PhoneNumber phone, string code)
    {
        // O Brevo quer o celular com o código do país e sem o "+".
        var body = new SmsBody(brevo.SenderName, phone.E164[1..], $"Zelafy: seu codigo e {code}. Nao compartilhe com ninguem.", "transactional");

        var request = new HttpRequestMessage(HttpMethod.Post, SendPath)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, Json), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(ApiKeyHeader, brevo.Key());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    /// <summary>
    /// O <c>messageId</c> da resposta de sucesso, só para o log. Qualquer problema ao lê-lo (corpo vazio, outro
    /// formato, prazo, cancelamento) devolve "não informado": o SMS já foi aceito e o envio não pode virar falha.
    /// </summary>
    private static async Task<string> ReadMessageId(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[MaximumResponseBytes];
            var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            using var document = JsonDocument.Parse(buffer.AsMemory(0, read));

            if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("messageId", out var id))
            {
                return NotInformed;
            }

            // Só caracteres de identificador: o valor vem de fora e vai para o log.
            var text = id.ValueKind is JsonValueKind.Number or JsonValueKind.String ? id.ToString() : string.Empty;
            return text.Length is >= 1 and <= 64 && text.All(IsIdentifierCharacter) ? text : NotInformed;
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or IOException or InvalidOperationException or OperationCanceledException)
        {
            return NotInformed;
        }
    }

    private static bool IsIdentifierCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.';

    private sealed record SmsBody(string Sender, string Recipient, string Content, string Type);
}
