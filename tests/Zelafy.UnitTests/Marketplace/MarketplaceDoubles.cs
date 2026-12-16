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
