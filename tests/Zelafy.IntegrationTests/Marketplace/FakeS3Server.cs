using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Zelafy.IntegrationTests.Marketplace;

internal sealed record FakeS3Object(byte[] Content, string ContentType);

internal sealed record FakeS3Request(string Method, string Path, IReadOnlyDictionary<string, string> Headers, int BodyLength);

/// <summary>
/// Um S3 de mentira, para o adaptador falar com alguma coisa de verdade pela rede sem tocar na AWS: um bucket,
/// os pedidos de guardar, ler e apagar um objeto, as respostas de erro do S3 (com o código no corpo, como ele faz) e a
/// conferência da assinatura (versão 4) de cada pedido com a chave de teste. Um pedido assinado com outra chave, outra
/// região ou outro caminho é recusado, como o S3 de verdade faria.
/// </summary>
internal sealed class FakeS3Server : IAsyncDisposable
{
    public const string BucketName = "zelafy-test-documents";

    public const string AccessKeyId = "AKIAFAKETESTKEY00000";

    public const string SecretAccessKey = "fake-secret-access-key-only-for-tests-0000";

    public const string Region = "sa-east-1";

    private const string StreamingPayload = "STREAMING-AWS4-HMAC-SHA256-PAYLOAD";

    private readonly WebApplication _app;

    private readonly ConcurrentDictionary<string, FakeS3Object> _objects = new();

    private readonly ConcurrentQueue<FakeS3Request> _requests = new();

    private readonly ConcurrentQueue<(int Status, string Code)> _faults = new();

    private FakeS3Server(WebApplication app, string url)
    {
        _app = app;
        Url = url;
    }

    /// <summary>O endereço do servidor (http, na porta que o sistema deu).</summary>
    public string Url { get; }

    /// <summary>Os pedidos que chegaram, do mais antigo ao mais novo.</summary>
    public IReadOnlyList<FakeS3Request> Requests => [.. _requests];

    public static FakeS3Server Start()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();

        FakeS3Server? server = null;
        app.Run(context => server!.Handle(context));
        app.Start();

        server = new FakeS3Server(app, app.Urls.First());
        return server;
    }

    /// <summary>O objeto guardado sob a chave, no bucket de teste, ou nulo.</summary>
    public FakeS3Object? Find(string key) => _objects.TryGetValue(key, out var found) ? found : null;

    /// <summary>As chaves guardadas, em ordem.</summary>
    public IReadOnlyList<string> Keys() => [.. _objects.Keys.Order(StringComparer.Ordinal)];

    /// <summary>Quantos erros combinados ainda não foram entregues (um teste que combinou a mais deixaria isto para o próximo).</summary>
    public int PendingFaults => _faults.Count;

    /// <summary>Guarda um objeto sem passar por um pedido (para preparar o que um teste vai ler).</summary>
    public void Seed(string key, byte[] content, string contentType = "image/jpeg") => _objects[key] = new FakeS3Object(content, contentType);

    /// <summary>Os próximos pedidos (que chegarem, na ordem) respondem este erro, antes de qualquer outra conferência.</summary>
    public void FailNext(int status, string code, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            _faults.Enqueue((status, code));
        }
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task Handle(HttpContext context)
    {
        var rawTarget = context.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget;
        var split = rawTarget.Split('?', 2);
        var path = split[0];
        var query = split.Length == 2 ? split[1] : string.Empty;

        using var received = new MemoryStream();
        await context.Request.Body.CopyToAsync(received);
        var body = received.ToArray();

        var headers = context.Request.Headers.ToDictionary(
            header => header.Key.ToLowerInvariant(), header => header.Value.ToString(), StringComparer.Ordinal);
        _requests.Enqueue(new FakeS3Request(context.Request.Method, path, headers, body.Length));

        if (_faults.TryDequeue(out var fault))
        {
            await Fail(context, fault.Status, fault.Code);
            return;
        }

        var auth = Authenticate(context.Request.Method, path, query, headers, body);
        if (auth.Error is not null)
        {
            await Fail(context, 403, auth.Error);
            return;
        }

        // Sobre http, o SDK manda o corpo em pedaços assinados (aws-chunked): cada pedaço leva a assinatura do anterior,
        // então um byte trocado no caminho derruba o pedido. Sobre https o corpo vai inteiro.
        if (headers.TryGetValue("x-amz-content-sha256", out var mode) && mode == StreamingPayload)
        {
            var decoded = DecodeChunks(body, auth);
            if (decoded is null || !headers.TryGetValue("x-amz-decoded-content-length", out var length) || length != decoded.Length.ToString(CultureInfo.InvariantCulture))
            {
                await Fail(context, 403, "XAmzContentSHA256Mismatch");
                return;
            }

            body = decoded;
        }

        var segments = Uri.UnescapeDataString(path).TrimStart('/').Split('/', 2);
        if (segments[0] != BucketName)
        {
            await Fail(context, 404, "NoSuchBucket");
            return;
        }

        var key = segments.Length == 2 ? segments[1] : string.Empty;
        if (key.Length == 0)
        {
            await Fail(context, 400, "InvalidRequest");
            return;
        }

        switch (context.Request.Method)
        {
            case "PUT":
                _objects[key] = new FakeS3Object(body, context.Request.ContentType ?? "application/octet-stream");
                context.Response.Headers.ETag = $"\"{Convert.ToHexStringLower(MD5.HashData(body))}\"";
                context.Response.StatusCode = 200;
                break;

            case "GET":
                if (!_objects.TryGetValue(key, out var found))
                {
                    await Fail(context, 404, "NoSuchKey");
                    return;
                }

                context.Response.StatusCode = 200;
                context.Response.ContentType = found.ContentType;
                context.Response.Headers.ETag = $"\"{Convert.ToHexStringLower(MD5.HashData(found.Content))}\"";
                context.Response.Headers.LastModified = DateTimeOffset.UtcNow.ToString("R", CultureInfo.InvariantCulture);
                await context.Response.Body.WriteAsync(found.Content);
                break;

            case "DELETE":
                _objects.TryRemove(key, out _);
                context.Response.StatusCode = 204;
                break;

            default:
                await Fail(context, 405, "MethodNotAllowed");
                break;
        }
    }

    private static async Task Fail(HttpContext context, int status, string code)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/xml";
        await context.Response.WriteAsync(
            $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Error><Code>{code}</Code><Message>{code}</Message><RequestId>fake</RequestId></Error>");
    }

    private sealed record Authentication(string? Error, byte[] SigningKey, string Seed, string Date, string Scope)
    {
        public static Authentication Refused(string error) => new(error, [], string.Empty, string.Empty, string.Empty);
    }

    /// <summary>Confere a assinatura do pedido: sem erro se confere; senão, o código de erro que o S3 daria.</summary>
    private static Authentication Authenticate(
        string method, string path, string query, IReadOnlyDictionary<string, string> headers, byte[] body)
    {
        if (!headers.TryGetValue("authorization", out var authorization) || !authorization.StartsWith("AWS4-HMAC-SHA256 ", StringComparison.Ordinal))
        {
            return Authentication.Refused("AccessDenied");
        }

        var fields = authorization["AWS4-HMAC-SHA256 ".Length..]
            .Split(',', StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
        if (!fields.TryGetValue("Credential", out var credential)
            || !fields.TryGetValue("SignedHeaders", out var signedHeaders)
            || !fields.TryGetValue("Signature", out var signature)
            || !headers.TryGetValue("x-amz-date", out var amzDate)
            || !headers.TryGetValue("x-amz-content-sha256", out var payloadHash))
        {
            return Authentication.Refused("AuthorizationHeaderMalformed");
        }

        var scope = credential.Split('/');
        if (scope.Length != 5 || scope[0] != AccessKeyId)
        {
            return Authentication.Refused("InvalidAccessKeyId");
        }

        if (scope[2] != Region || scope[3] != "s3" || scope[4] != "aws4_request")
        {
            return Authentication.Refused("AuthorizationHeaderMalformed");
        }

        // O corpo que chegou tem de ser o que o pedido jurou (a soma vai no cabeçalho, e entra na assinatura).
        if (payloadHash.Length == 64 && payloadHash != Convert.ToHexStringLower(SHA256.HashData(body)))
        {
            return Authentication.Refused("XAmzContentSHA256Mismatch");
        }

        var canonicalHeaders = new StringBuilder();
        foreach (var name in signedHeaders.Split(';'))
        {
            if (!headers.TryGetValue(name, out var value))
            {
                return Authentication.Refused("AuthorizationHeaderMalformed");
            }

            canonicalHeaders.Append(name).Append(':').Append(string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))).Append('\n');
        }

        var canonicalQuery = string.Join('&', query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Contains('=', StringComparison.Ordinal) ? pair : pair + "=")
            .Order(StringComparer.Ordinal));
        var canonicalRequest = string.Join('\n', method, path, canonicalQuery, canonicalHeaders.ToString(), signedHeaders, payloadHash);
        var scopeText = string.Join('/', scope[1], scope[2], scope[3], scope[4]);

        var stringToSign = string.Join(
            '\n',
            "AWS4-HMAC-SHA256",
            amzDate,
            scopeText,
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalRequest))));

        var key = Hmac(Encoding.UTF8.GetBytes("AWS4" + SecretAccessKey), scope[1]);
        key = Hmac(key, scope[2]);
        key = Hmac(key, scope[3]);
        key = Hmac(key, scope[4]);
        var expected = Convert.ToHexStringLower(Hmac(key, stringToSign));

        return string.Equals(expected, signature, StringComparison.Ordinal)
            ? new Authentication(null, key, signature, amzDate, scopeText)
            : Authentication.Refused("SignatureDoesNotMatch");
    }

    /// <summary>
    /// Junta os pedaços do corpo "aws-chunked" conferindo a assinatura de cada um (que depende da anterior e do conteúdo);
    /// nulo se algo não bate.
    /// </summary>
    private static byte[]? DecodeChunks(byte[] body, Authentication auth)
    {
        var emptyHash = Convert.ToHexStringLower(SHA256.HashData([]));
        using var decoded = new MemoryStream();
        var previous = auth.Seed;
        var position = 0;

        while (true)
        {
            var lineEnd = Array.IndexOf(body, (byte)'\r', position);
            if (lineEnd < 0 || lineEnd + 1 >= body.Length || body[lineEnd + 1] != (byte)'\n')
            {
                return null;
            }

            var header = Encoding.ASCII.GetString(body, position, lineEnd - position).Split(";chunk-signature=", 2);
            if (header.Length != 2 || !int.TryParse(header[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var size))
            {
                return null;
            }

            var dataStart = lineEnd + 2;
            if (dataStart + size > body.Length)
            {
                return null;
            }

            var data = body.AsSpan(dataStart, size);
            var stringToSign = string.Join('\n', "AWS4-HMAC-SHA256-PAYLOAD", auth.Date, auth.Scope, previous, emptyHash, Convert.ToHexStringLower(SHA256.HashData(data)));
            var expected = Convert.ToHexStringLower(Hmac(auth.SigningKey, stringToSign));
            if (!string.Equals(expected, header[1], StringComparison.Ordinal))
            {
                return null;
            }

            previous = expected;
            if (size == 0)
            {
                return decoded.ToArray();
            }

            decoded.Write(data);
            position = dataStart + size + 2; // o fim de linha que fecha o pedaço
        }
    }

    private static byte[] Hmac(byte[] key, string data) => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(data));
}
