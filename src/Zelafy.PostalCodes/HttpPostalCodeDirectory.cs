using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.PostalCodes;

namespace Zelafy.PostalCodes;

/// <summary>
/// Pergunta o CEP aos serviços públicos, um depois do outro, até um responder. Cada um tem um prazo curto, sem repetição:
/// alguém está esperando na tela. A resposta fica na memória do processo (um CEP quase nunca muda), o que também evita
/// consultar demais serviços gratuitos. O CEP nunca vai para o log: ele diz onde a pessoa mora.
/// </summary>
internal sealed class HttpPostalCodeDirectory : IPostalCodeDirectory, IDisposable
{
    public const string HttpClientName = "postal-codes";

    internal static readonly TimeSpan TimeoutPerSource = TimeSpan.FromSeconds(3);

    internal static readonly TimeSpan FoundLifetime = TimeSpan.FromHours(24);

    /// <summary>Um CEP novo pode passar a existir: a ausência é esquecida bem antes.</summary>
    internal static readonly TimeSpan NotFoundLifetime = TimeSpan.FromMinutes(10);

    /// <summary>O prazo de cada serviço; só os testes o trocam.</summary>
    internal TimeSpan Patience { get; init; } = TimeoutPerSource;

    private const int MaximumCachedAddresses = 10_000;

    private const int MaximumResponseBytes = 16 * 1024;

    private readonly IHttpClientFactory _httpClients;
    private readonly IReadOnlyList<PostalCodeSource> _sources;
    private readonly ILogger<HttpPostalCodeDirectory> _logger;
    private readonly MemoryCache _cache;

    public HttpPostalCodeDirectory(IHttpClientFactory httpClients, TimeProvider time, ILogger<HttpPostalCodeDirectory> logger)
    {
        _httpClients = httpClients;
        _sources = [new BrasilApiSource(), new ViaCepSource()];
        _logger = logger;
        _cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = MaximumCachedAddresses, Clock = new CacheClock(time) });
    }

    public async Task<PostalCodeLookup> Find(string postalCode, Func<PostalCodeAddress, bool> isUsable, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(postalCode);
        ArgumentNullException.ThrowIfNull(isUsable);
        if (postalCode.Length != 8 || !postalCode.All(char.IsAsciiDigit))
        {
            // Sem repetir o valor. O CEP vai no endereço da consulta: só dígitos passam daqui.
            throw new ArgumentException("O CEP deve ter 8 dígitos.", nameof(postalCode));
        }

        if (_cache.TryGetValue(postalCode, out PostalCodeLookup? known))
        {
            return known!;
        }

        foreach (var source in _sources)
        {
            var answer = await Ask(source, postalCode, cancellationToken);
            if (answer.Outcome == PostalCodeOutcome.NotFound || (answer.Address is { } address && PostalCodeRanges.CanBeIn(postalCode, address.State) && isUsable(address)))
            {
                return Remember(postalCode, answer);
            }

            if (answer.Outcome == PostalCodeOutcome.Found)
            {
                PostalCodeLog.AddressNotUsable(_logger, source.Name);
            }
        }

        return PostalCodeLookup.Unavailable;
    }

    public void Dispose() => _cache.Dispose();

    private PostalCodeLookup Remember(string postalCode, PostalCodeLookup answer)
    {
        var lifetime = answer.Outcome == PostalCodeOutcome.Found ? FoundLifetime : NotFoundLifetime;
        return _cache.Set(postalCode, answer, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = lifetime });
    }

    private async Task<PostalCodeLookup> Ask(PostalCodeSource source, string postalCode, CancellationToken cancellationToken)
    {
        using var client = _httpClients.CreateClient(HttpClientName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Patience);
        var started = Stopwatch.GetTimestamp();

        try
        {
            using var response = await client.GetAsync(source.AddressOf(postalCode), HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            using var body = await ReadBody(response, deadline.Token);
            var answer = source.Read(postalCode, response.StatusCode, body?.RootElement);

            if (answer.Outcome == PostalCodeOutcome.Unavailable)
            {
                PostalCodeLog.NoAnswer(_logger, source.Name, $"status {(int)response.StatusCode}", ElapsedMs(started));
            }

            return answer;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            // Só o tipo da falha: a mensagem da exceção pode trazer o endereço da consulta, que tem o CEP.
            PostalCodeLog.NoAnswer(_logger, source.Name, exception.GetType().Name, ElapsedMs(started));
            return PostalCodeLookup.Unavailable;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            PostalCodeLog.NoAnswer(_logger, source.Name, "timeout", ElapsedMs(started));
            return PostalCodeLookup.Unavailable;
        }
    }

    private static long ElapsedMs(long started) => (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    /// <summary>O JSON da resposta, ou nulo se não é JSON ou é grande demais para ser um endereço.</summary>
    private static async Task<JsonDocument?> ReadBody(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[MaximumResponseBytes];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        try
        {
            return JsonDocument.Parse(buffer.AsMemory(0, read));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class CacheClock(TimeProvider time) : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow => time.GetUtcNow();
    }
}
