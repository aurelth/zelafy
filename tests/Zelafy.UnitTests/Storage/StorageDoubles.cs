using Zelafy.Identity.Application.Abstractions;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.UnitTests.Storage;

/// <summary>A lista de arquivos por apagar, em memória: a mesma para os documentos e para as fotos de perfil.</summary>
internal sealed class InMemoryDiscards : IDiscardedDocumentRepository, IDiscardedPhotoRepository
{
    public List<string> Pending { get; } = [];

    /// <summary>Anotar falha: o banco caiu depois de o arquivo novo já estar guardado.</summary>
    public bool FailOnAdd { get; set; }

    public Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (FailOnAdd)
        {
            throw new InvalidOperationException("banco fora do ar");
        }

        Pending.Add(storageKey);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListPending(int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<string>>([.. Pending.Take(limit)]);

    public Task Complete(string storageKey, CancellationToken cancellationToken)
    {
        Pending.Remove(storageKey);
        return Task.CompletedTask;
    }
}

/// <summary>O armazenamento de mentira: guarda os bytes por chave e falha nas chaves que o teste mandar.</summary>
internal sealed class InMemoryStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public Dictionary<string, string> ContentTypes { get; } = [];

    /// <summary>Toda gravação falha, para provar o que o handler faz com um erro do armazenamento.</summary>
    public bool FailOnPut { get; set; }

    /// <summary>Chaves cujo apagar falha, uma por vez.</summary>
    public HashSet<string> FailOnDelete { get; } = [];

    /// <summary>Todo apagar falha: prova que uma limpeza que não deu certo não esconde o erro que a motivou.</summary>
    public bool FailAllDeletes { get; set; }

    public Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        if (FailOnPut)
        {
            throw new IOException("falhou");
        }

        using var copy = new MemoryStream();
        content.CopyTo(copy);
        Files[key] = copy.ToArray();
        ContentTypes[key] = contentType;
        return Task.CompletedTask;
    }

    /// <summary>Toda abertura falha, para provar o que o painel responde a um erro do armazenamento.</summary>
    public bool FailOnOpen { get; set; }

    public Task<Stream?> Open(string key, CancellationToken cancellationToken)
    {
        if (FailOnOpen)
        {
            throw new IOException("falhou");
        }

        return Task.FromResult<Stream?>(Files.TryGetValue(key, out var bytes) ? new MemoryStream(bytes) : null);
    }

    public Task Delete(string key, CancellationToken cancellationToken)
    {
        if (FailAllDeletes || FailOnDelete.Contains(key))
        {
            throw new IOException("falhou");
        }

        Files.Remove(key);
        ContentTypes.Remove(key);
        return Task.CompletedTask;
    }
}
