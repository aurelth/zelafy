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
/// <item>O log leva o status, a duração e o <c>messageId</c> do Brevo; quando ele recusa, também o <c>code</c> e a
/// <c>message</c> do erro dele, que dizem por que (remetente inválido, crédito acabado...). Só esses dois campos são
/// lidos: o <c>code</c> só se parecer um identificador, e a <c>message</c> com todo dígito trocado por <c>#</c>, a chave
/// apagada, só ASCII e no máximo 120 caracteres. Nunca o código, o celular, o texto do SMS, a chave da API nem o resto
/// do corpo.</item>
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

    /// <summary>O que se lê do corpo da resposta, de sucesso ou de erro: o resto não importa.</summary>
    private const int MaximumResponseBytes = 4096;

    private const int MaximumBrevoCodeLength = 40;

    private const int MaximumMessageIdLength = 64;

    private const int MaximumReasonLength = 120;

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
                var (brevoCode, reason) = await ReadRejection(response, brevo.Key(), deadline.Token);
                IdentityLog.SmsRejected(logger, (int)response.StatusCode, elapsed, brevoCode, reason);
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
    /// O JSON do corpo da resposta, ou nulo se não der para lê-lo (vazio, outro formato, grande demais, prazo,
    /// cancelamento). O Brevo já respondeu e o envio já foi decidido: ler o corpo nunca pode mudar o resultado.
    /// </summary>
    private static async Task<JsonDocument?> ReadBody(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var buffer = new byte[MaximumResponseBytes];
            var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            return JsonDocument.Parse(buffer.AsMemory(0, read));
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or IOException or InvalidOperationException or OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>
    /// O <c>messageId</c> da resposta de sucesso, só para o log. Qualquer problema ao lê-lo devolve "não informado":
    /// o SMS já foi aceito e o envio não pode virar falha.
    /// </summary>
    private static async Task<string> ReadMessageId(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var document = await ReadBody(response, cancellationToken);
        return document is null ? NotInformed : Identifier(document.RootElement, "messageId", MaximumMessageIdLength);
    }

    /// <summary>
    /// O <c>code</c> e a <c>message</c> do erro do Brevo, só para o log: é o que diz por que ele recusou. Os dois valores
    /// vêm de fora e vão para o log, então passam por um filtro (ver <see cref="Identifier"/> e <see cref="Scrubbed"/>).
    /// </summary>
    private static async Task<(string Code, string Reason)> ReadRejection(
        HttpResponseMessage response,
        string apiKey,
        CancellationToken cancellationToken)
    {
        using var document = await ReadBody(response, cancellationToken);
        return document is null
            ? (NotInformed, NotInformed)
            : (Identifier(document.RootElement, "code", MaximumBrevoCodeLength), Scrubbed(document.RootElement, "message", apiKey));
    }

    /// <summary>Um campo que só vale se parecer um identificador (letras, dígitos, hífen, sublinhado e ponto, até o tamanho dado).</summary>
    private static string Identifier(JsonElement root, string name, int maximumLength)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return NotInformed;
        }

        var text = value.ValueKind is JsonValueKind.Number or JsonValueKind.String ? value.ToString() : string.Empty;
        return text.Length >= 1 && text.Length <= maximumLength && text.All(IsIdentifierCharacter) ? text : NotInformed;
    }

    /// <summary>
    /// Um texto do Brevo que vai para o log: a chave apagada, todo dígito trocado por <c>#</c> (um número de celular ou
    /// um código nunca passa, nem escrito em pedaços), só ASCII visível e no máximo <see cref="MaximumReasonLength"/> caracteres.
    /// </summary>
    private static string Scrubbed(JsonElement root, string name, string apiKey)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return NotInformed;
        }

        var text = value.GetString() ?? string.Empty;
        if (apiKey.Length > 0)
        {
            text = text.Replace(apiKey, "***", StringComparison.Ordinal);
        }

        var builder = new StringBuilder();
        foreach (var character in text)
        {
            if (builder.Length >= MaximumReasonLength)
            {
                builder.Append("...");
                break;
            }

            builder.Append(char.IsAsciiDigit(character) ? '#' : char.IsAscii(character) && !char.IsControl(character) ? character : '?');
        }

        var scrubbed = builder.ToString().Trim();
        return scrubbed.Length == 0 ? NotInformed : scrubbed;
    }

    private static bool IsIdentifierCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.';

    private sealed record SmsBody(string Sender, string Recipient, string Content, string Type);
}
