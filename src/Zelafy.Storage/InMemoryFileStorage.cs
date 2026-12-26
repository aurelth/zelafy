using System.Collections.Concurrent;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Storage;

/// <summary>
/// Guarda as fotos na memória do processo: serve ao desenvolvimento e aos testes, e perde tudo ao reiniciar. Tem um
/// teto de bytes para que quem envia fotos sem parar não derrube o processo.
/// </summary>
internal sealed class InMemoryFileStorage : IFileStorage
{
    internal const long CapacityBytes = 128L * 1024 * 1024;

    private readonly ConcurrentDictionary<string, byte[]> _files = new();

    private readonly object _gate = new();

    private long _usedBytes;

    public int Count => _files.Count;

    public long UsedBytes => Interlocked.Read(ref _usedBytes);

    public async Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(content);

        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        var bytes = copy.ToArray();

        lock (_gate)
        {
            var replaced = _files.TryGetValue(key, out var previous) ? previous.Length : 0;
            if (_usedBytes - replaced + bytes.Length > CapacityBytes)
            {
                throw new InvalidOperationException("O armazenamento de arquivos em memória está cheio.");
            }

            _files[key] = bytes;
            _usedBytes += bytes.Length - replaced;
        }
    }

    public Task<Stream?> Open(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        // Uma cópia só para leitura: quem lê não mexe no que está guardado, e apagar o arquivo durante a leitura não a corta.
        return Task.FromResult<Stream?>(_files.TryGetValue(key, out var bytes) ? new MemoryStream(bytes, writable: false) : null);
    }

    public Task Delete(string key, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_files.TryRemove(key, out var removed))
            {
                _usedBytes -= removed.Length;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>O que está guardado sob a chave, ou nulo: só os testes leem (o painel do Admin lê por <see cref="Open"/>).</summary>
    internal byte[]? Read(string key) => _files.TryGetValue(key, out var bytes) ? bytes : null;

    /// <summary>As chaves guardadas de uma pessoa, dos documentos ou de outra pasta: só os testes leem.</summary>
    internal IReadOnlyList<string> KeysOf(Guid userId, string folder = "verification")
        => [.. _files.Keys.Where(key => key.StartsWith($"{folder}/{userId:N}/", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
}
