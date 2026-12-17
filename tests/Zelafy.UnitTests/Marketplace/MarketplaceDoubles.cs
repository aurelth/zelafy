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

    /// <summary>Quantas vezes a lista foi pedida e com que limite: prova que a lista do painel tem teto.</summary>
    public List<(VerificationStatus Status, int Limit)> Listed { get; } = [];

    public Task<IReadOnlyList<ProfessionalProfile>> ListByStatus(VerificationStatus status, int limit, CancellationToken cancellationToken)
    {
        Listed.Add((status, limit));
        var inStatus = Items.Where(item => item.Status == status);
        var ordered = status == VerificationStatus.InReview
            ? inStatus.OrderBy(item => item.SubmittedAt).ThenBy(item => item.UserId)
            : inStatus.OrderByDescending(item => item.ReviewedAt).ThenBy(item => item.UserId);
        return Task.FromResult<IReadOnlyList<ProfessionalProfile>>([.. ordered.Take(limit)]);
    }

    public Task<IReadOnlyDictionary<VerificationStatus, int>> CountByStatus(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyDictionary<VerificationStatus, int>>(
            Items.GroupBy(item => item.Status).ToDictionary(group => group.Key, group => group.Count()));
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

/// <summary>Os avisos de mentira: os mesmos objetos do domínio fazem de linhas do banco.</summary>
internal sealed class InMemoryNotices : IVerificationNoticeRepository
{
    public List<VerificationNotice> Items { get; } = [];

    /// <summary>Avisos cuja reserva outro processo ganha: a reserva devolve falso e nada muda.</summary>
    public HashSet<Guid> LostToAnotherProcess { get; } = [];

    /// <summary>O limite com que o despachante pediu os avisos da vez.</summary>
    public List<int> Limits { get; } = [];

    public Task Add(VerificationNotice notice, CancellationToken cancellationToken)
    {
        Items.Add(notice);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VerificationNotice>> ListDue(DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        Limits.Add(limit);
        return Task.FromResult<IReadOnlyList<VerificationNotice>>(
            [.. Items.Where(notice => notice.IsDue(now)).OrderBy(notice => notice.CreatedAt).ThenBy(notice => notice.Id).Take(limit)]);
    }

    public Task<bool> TryStartAttempt(VerificationNotice notice, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (LostToAnotherProcess.Contains(notice.Id))
        {
            return Task.FromResult(false);
        }

        notice.StartAttempt(now);
        return Task.FromResult(true);
    }

    public Task MarkSent(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var notice = Items.Single(item => item.Id == id);
        if (notice.IsPending)
        {
            notice.MarkSent(now);
        }

        return Task.CompletedTask;
    }

    public Task GiveUp(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var notice = Items.Single(item => item.Id == id);
        if (notice.IsPending)
        {
            notice.GiveUp(now);
        }

        return Task.CompletedTask;
    }
}

/// <summary>O diretório de pessoas do Identity de mentira: devolve só os cartões que o teste cadastrou.</summary>
internal sealed class FakeDirectory : IUserDirectory
{
    public Dictionary<Guid, UserCard> Cards { get; } = [];

    /// <summary>Quantas vezes o diretório foi perguntado: uma ida só por consulta, não uma por pessoa.</summary>
    public List<IReadOnlyCollection<Guid>> Asked { get; } = [];

    public Task<IReadOnlyDictionary<Guid, UserCard>> Find(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        Asked.Add(userIds);
        return Task.FromResult<IReadOnlyDictionary<Guid, UserCard>>(
            userIds.Where(Cards.ContainsKey).Distinct().ToDictionary(id => id, id => Cards[id]));
    }
}

/// <summary>O envio de SMS do Identity de mentira: guarda cada texto e devolve o que o teste mandar, na ordem.</summary>
internal sealed class FakeTextMessages : IUserTextMessages
{
    private readonly Queue<Result> _script = new();

    public List<(Guid UserId, string Text)> Sent { get; } = [];

    /// <summary>O que o envio devolve quando o roteiro acabou.</summary>
    public Result Outcome { get; set; } = Result.Success();

    /// <summary>O envio lança esta exceção (uma vez por chamada), como faria um texto recusado por quem o confere.</summary>
    public Exception? Throw { get; set; }

    /// <summary>Roda no instante em que o provedor é chamado, antes da resposta: deixa o teste olhar o estado a essa altura.</summary>
    public Action? OnSend { get; set; }

    /// <summary>As respostas das próximas chamadas, na ordem.</summary>
    public void Script(params Result[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            _script.Enqueue(outcome);
        }
    }

    public Task<Result> Send(Guid userId, string text, CancellationToken cancellationToken)
    {
        Sent.Add((userId, text));
        OnSend?.Invoke();
        if (Throw is { } error)
        {
            throw error;
        }

        return Task.FromResult(_script.Count > 0 ? _script.Dequeue() : Outcome);
    }
}
