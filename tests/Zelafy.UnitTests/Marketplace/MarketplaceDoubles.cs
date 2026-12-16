using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

// Dublês escritos à mão: guardam tudo em memória, o que basta para provar o que os handlers decidem.

/// <summary>A ordem em que os dublês foram chamados: prova que o papel é pedido antes de o perfil ser lido ou gravado.</summary>
internal sealed class CallLog
{
    public List<string> Calls { get; } = [];
}

internal sealed class InMemoryProfiles(CallLog log) : IProfessionalProfileRepository
{
    public List<ProfessionalProfile> Items { get; } = [];

    /// <summary>O que foi entregue para criar: um handler que cria e não grava perde o perfil.</summary>
    public List<ProfessionalProfile> Added { get; } = [];

    /// <summary>O que foi entregue para trocar.</summary>
    public List<ProfessionalProfile> Updated { get; } = [];

    public Task<ProfessionalProfile?> Find(Guid userId, CancellationToken cancellationToken)
    {
        log.Calls.Add("find");
        return Task.FromResult(Items.FirstOrDefault(item => item.UserId == userId));
    }

    public Task Add(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        log.Calls.Add("add");
        Items.Add(profile);
        Added.Add(profile);
        return Task.CompletedTask;
    }

    public Task Update(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        log.Calls.Add("update");
        Updated.Add(profile);
        return Task.CompletedTask;
    }

    /// <summary>O que foi entregue para gravar a situação da verificação.</summary>
    public List<ProfessionalProfile> VerificationUpdated { get; } = [];

    public Task<ProfessionalProfile?> FindForUpdate(Guid userId, CancellationToken cancellationToken)
    {
        log.Calls.Add("find-for-update");
        return Task.FromResult(Items.FirstOrDefault(item => item.UserId == userId));
    }

    public Task UpdateVerification(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        log.Calls.Add("update-verification");
        VerificationUpdated.Add(profile);
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryDocuments(CallLog log) : IVerificationDocumentRepository
{
    public List<VerificationDocument> Items { get; } = [];

    /// <summary>Um erro para o próximo gravar: prova que o handler desfaz o que já tinha feito.</summary>
    public Exception? FailOnWrite { get; set; }

    public Task<IReadOnlyList<VerificationDocument>> List(Guid userId, CancellationToken cancellationToken)
    {
        log.Calls.Add("list-documents");

        // Fora de ordem de propósito: quem mostra a lista é que põe na ordem da tela.
        return Task.FromResult<IReadOnlyList<VerificationDocument>>(
            [.. Items.Where(item => item.UserId == userId).OrderByDescending(item => item.Type, StringComparer.Ordinal)]);
    }

    public Task<VerificationDocument?> Find(Guid userId, string type, CancellationToken cancellationToken)
        => Task.FromResult(Items.FirstOrDefault(item => item.UserId == userId && item.Type == type));

    public Task Add(VerificationDocument document, CancellationToken cancellationToken)
    {
        log.Calls.Add("add-document");
        ThrowIfAsked();
        Items.Add(document);
        return Task.CompletedTask;
    }

    public Task Update(VerificationDocument document, CancellationToken cancellationToken)
    {
        log.Calls.Add("update-document");
        ThrowIfAsked();
        return Task.CompletedTask;
    }

    public Task Remove(Guid userId, string type, CancellationToken cancellationToken)
    {
        log.Calls.Add("remove-document");
        Items.RemoveAll(item => item.UserId == userId && item.Type == type);
        return Task.CompletedTask;
    }

    private void ThrowIfAsked()
    {
        if (FailOnWrite is { } error)
        {
            throw error;
        }
    }
}

internal sealed class InMemoryDiscards : IDiscardedDocumentRepository
{
    public List<string> Pending { get; } = [];

    public Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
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
internal sealed class InMemoryStorage : IDocumentStorage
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

/// <summary>Um fluxo que não deixa pular para o fim: prova que o limite vale mesmo sem saber o tamanho de antemão.</summary>
internal sealed class UnseekableStream(byte[] bytes) : Stream
{
    private readonly MemoryStream _inner = new(bytes);

    /// <summary>Quantos bytes foram lidos: um arquivo enorme não pode ser lido inteiro.</summary>
    public long BytesRead { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _inner.Read(buffer, offset, count);
        BytesRead += read;
        return read;
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = _inner.Read(buffer.Span);
        BytesRead += read;
        return ValueTask.FromResult(read);
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

/// <summary>O Identity de mentira: registra quem pediu o papel e devolve o que o teste mandar.</summary>
internal sealed class FakeRoleGrants(CallLog log) : IUserRoleGrants
{
    public List<Guid> Asked { get; } = [];

    /// <summary>O que o pedido devolve; os testes trocam por uma falha quando precisam.</summary>
    public Result Outcome { get; set; } = Result.Success();

    public Task<Result> GrantProfessional(Guid userId, CancellationToken cancellationToken)
    {
        log.Calls.Add("grant");
        Asked.Add(userId);
        return Task.FromResult(Outcome);
    }
}

/// <summary>Relógio que só anda quando o teste manda.</summary>
internal sealed class MovableClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
