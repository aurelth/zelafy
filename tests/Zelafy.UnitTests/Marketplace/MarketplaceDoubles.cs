using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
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
internal sealed class InMemoryNotices : INoticeRepository
{
    public List<Notice> Items { get; } = [];

    /// <summary>Avisos cuja reserva outro processo ganha: a reserva devolve falso e nada muda.</summary>
    public HashSet<Guid> LostToAnotherProcess { get; } = [];

    /// <summary>O limite com que o despachante pediu os avisos da vez.</summary>
    public List<int> Limits { get; } = [];

    public Task Add(Notice notice, CancellationToken cancellationToken)
    {
        Items.Add(notice);
        return Task.CompletedTask;
    }

    /// <summary>Os pedidos novos contados aos profissionais: quem recebe é regra do banco, provada na integração.</summary>
    public List<(Guid OrderId, DateTimeOffset At)> NewOrders { get; } = [];

    public Task AddForNewOrder(Order order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        NewOrders.Add((order.Id, now));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Notice>> ListDue(DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        Limits.Add(limit);
        return Task.FromResult<IReadOnlyList<Notice>>(
            [.. Items.Where(notice => notice.IsDue(now)).OrderBy(notice => notice.CreatedAt).ThenBy(notice => notice.Id).Take(limit)]);
    }

    public Task<bool> TryStartAttempt(Notice notice, DateTimeOffset now, CancellationToken cancellationToken)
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
