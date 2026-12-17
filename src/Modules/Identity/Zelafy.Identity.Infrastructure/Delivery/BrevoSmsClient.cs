using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;

namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// O envio de um SMS pela API de SMS transacional do Brevo, comum a tudo o que o Zelafy manda por SMS (o código de login
/// e os avisos). Regras deste envio, todas de propósito:
/// <list type="bullet">
/// <item>Uma tentativa só, sem repetição automática: repetir poderia gastar outro crédito e entregar duas mensagens.
/// Quem quer repetir (os avisos) decide isso por conta própria, com limite.</item>
/// <item>Qualquer resposta que não seja de sucesso, o prazo vencido ou uma falha de rede devolve falso; o motivo vai só
/// para o log. O cancelamento de quem chamou NÃO é falha de envio: é relançado.</item>
/// <item>O log leva o status, a duração e o <c>messageId</c> do Brevo; quando ele recusa, também o <c>code</c> e a
/// <c>message</c> do erro dele, que dizem por que (remetente inválido, crédito acabado...). Só esses dois campos são
/// lidos: o <c>code</c> só se parecer um identificador, e a <c>message</c> com todo dígito trocado por <c>#</c>, a chave
/// e o texto do SMS apagados, só ASCII e no máximo 120 caracteres. Nunca o código, o celular, o texto do SMS, a chave da API nem o resto
/// do corpo.</item>
/// <item>O texto é de quem chama; os dois tipos de SMS do Zelafy são ASCII e curtos (um segmento só): sem acento, para as
/// operadoras não o trocarem nem o dividirem.</item>
/// </list>
/// </summary>
internal sealed class BrevoSmsClient(
    IHttpClientFactory httpClients,
    IOptions<OtpInfrastructureOptions> options,
    ILogger logger)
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

    /// <summary>Manda o texto ao celular. Devolve verdadeiro se o Brevo aceitou o SMS e falso em qualquer outro caso.</summary>
    /// <param name="phone">Quem recebe.</param>
    /// <param name="content">O texto, que não vai para o log.</param>
    /// <param name="kind">Que SMS é este ("codigo de login", "aviso"), só para o log.</param>
    /// <param name="cancellationToken">O cancelamento de quem chamou.</param>
    public async Task<bool> Send(PhoneNumber phone, string content, string kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);

        var brevo = options.Value.Brevo;
        using var request = BuildRequest(brevo, phone, content);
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
                var (brevoCode, reason) = await ReadRejection(response, brevo.Key(), content, deadline.Token);
                IdentityLog.SmsRejected(logger, kind, (int)response.StatusCode, elapsed, brevoCode, reason);
                return false;
            }

            // O SMS já foi aceito: nada que aconteça ao ler o corpo muda isso.
            IdentityLog.SmsAccepted(logger, kind, (int)response.StatusCode, elapsed, await ReadMessageId(response, deadline.Token));
            return true;
        }
        catch (HttpRequestException exception)
        {
            // Só o tipo da falha vai para o log: a mensagem da exceção pode trazer detalhes do endereço.
            IdentityLog.SmsUnreachable(logger, kind, exception.HttpRequestError.ToString(), ElapsedMs(started));
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            IdentityLog.SmsUnreachable(logger, kind, "timeout", ElapsedMs(started));
            return false;
        }
    }

    private static long ElapsedMs(long started) => (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    private static HttpRequestMessage BuildRequest(BrevoSmsOptions brevo, PhoneNumber phone, string content)
    {
        // O Brevo quer o celular com o código do país e sem o "+".
        var body = new SmsBody(brevo.SenderName, phone.E164[1..], content, "transactional");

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
        string content,
        CancellationToken cancellationToken)
    {
        using var document = await ReadBody(response, cancellationToken);
        return document is null
            ? (NotInformed, NotInformed)
            : (Identifier(document.RootElement, "code", MaximumBrevoCodeLength), Scrubbed(document.RootElement, "message", apiKey, content));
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
    /// Um texto do Brevo que vai para o log: a chave e o texto do SMS apagados, todo dígito trocado por <c>#</c> (um número de celular ou
    /// um código nunca passa, nem escrito em pedaços), só ASCII visível e no máximo <see cref="MaximumReasonLength"/> caracteres.
    /// </summary>
    private static string Scrubbed(JsonElement root, string name, string apiKey, string content)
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

        // Um provedor que devolva o texto do SMS no erro não o leva para o log.
        if (content.Length > 0)
        {
            text = text.Replace(content, "***", StringComparison.Ordinal);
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
