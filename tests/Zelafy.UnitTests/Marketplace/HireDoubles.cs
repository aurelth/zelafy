using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.Payments;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>As contratações em memória. Como no banco, uma segunda atual no mesmo pedido é um erro.</summary>
internal sealed class InMemoryHires(InMemoryOrders orders) : IHireRepository
{
    public List<Hire> Items { get; } = [];

    /// <summary>O que foi entregue para gravar: um handler que muda e não grava perde a mudança.</summary>
    public List<Guid> Updated { get; } = [];

    public List<(Guid Order, Guid Proposal)> PartiesUpdated { get; } = [];

    public Task<Hire?> Find(Guid hireId, CancellationToken cancellationToken) => Task.FromResult(Items.SingleOrDefault(hire => hire.Id == hireId));

    public Task<Hire?> FindCurrent(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(hire => hire.OrderId == orderId && IsCurrent(hire)));

    public Task<Hire?> FindLatest(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Items.LastOrDefault(hire => hire.OrderId == orderId && hire.Status is not (HireStatus.Declined or HireStatus.Expired)));

    public Task<IReadOnlyList<Hire>> ListCurrent(IReadOnlyList<Guid> orderIds, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Hire>>([.. Items.Where(hire => orderIds.Contains(hire.OrderId) && IsCurrent(hire))]);

    public Task<IReadOnlyList<HireOfOrder>> ListJobs(Guid professionalId, int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<HireOfOrder>>(
            [.. Items.Where(hire => hire.ProfessionalId == professionalId && hire.Status is HireStatus.Paid or HireStatus.Cancelled)
                .Take(limit)
                .Select(hire => new HireOfOrder(hire, orders.Items.Single(order => order.Id == hire.OrderId)))]);

    public Task<IReadOnlyList<Guid>> ListUnsettled(int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Guid>>(
            [.. Items.Where(hire => hire.Status == HireStatus.AwaitingPayment || hire.NeedsRefund).Take(limit).Select(hire => hire.Id)]);

    public Task Add(Hire hire, CancellationToken cancellationToken)
    {
        if (Items.Any(item => item.OrderId == hire.OrderId && IsCurrent(item)))
        {
            throw new InvalidOperationException("ix_hires_current_order");
        }

        Items.Add(hire);
        return Task.CompletedTask;
    }

    public Task Update(Hire hire, CancellationToken cancellationToken)
    {
        Updated.Add(hire.Id);
        return Task.CompletedTask;
    }

    public Task UpdateParties(Order order, Proposal proposal, CancellationToken cancellationToken)
    {
        PartiesUpdated.Add((order.Id, proposal.Id));
        return Task.CompletedTask;
    }

    private static bool IsCurrent(Hire hire) => hire.Status is HireStatus.AwaitingPayment or HireStatus.Paid;
}

internal sealed class FakeContacts : IUserContacts
{
    public Dictionary<Guid, string> Phones { get; } = [];

    /// <summary>De quem o telefone foi pedido: antes do pagamento, de ninguém.</summary>
    public List<Guid> Asked { get; } = [];

    public Task<string?> FindPhone(Guid userId, CancellationToken cancellationToken)
    {
        Asked.Add(userId);
        return Task.FromResult(Phones.GetValueOrDefault(userId));
    }
}

/// <summary>O provedor de mentira de verdade, com escutas e com o que o teste mandar no lugar da resposta.</summary>
internal sealed class GatewayStub : IPaymentGateway, ISimulatedPayments
{
    private readonly SimulatedPaymentGateway _inner = new();

    public bool IsAvailable { get; set; } = true;

    public bool IsSimulated => true;

    public List<PaymentCharge> Charges { get; } = [];

    public List<Guid> Cancelled { get; } = [];

    public List<Guid> Refunded { get; } = [];

    /// <summary>O que o cancelamento responde; nulo deixa a resposta do provedor de mentira.</summary>
    public PaymentState? OnCancel { get; set; }

    public PaymentState? OnFind { get; set; }

    public bool AcceptsRefunds { get; set; } = true;

    /// <summary>A cobrança é feita, e a resposta se perde no caminho.</summary>
    public bool LoseTheAnswer { get; set; }

    public async Task<PaymentState> Charge(PaymentCharge charge, CancellationToken cancellationToken)
    {
        Charges.Add(charge);
        var state = await _inner.Charge(charge, cancellationToken);
        return LoseTheAnswer ? throw new HttpRequestException("sem resposta") : state;
    }

    public Task<PaymentState> Find(Guid reference, CancellationToken cancellationToken)
        => OnFind is { } state ? Task.FromResult(state) : _inner.Find(reference, cancellationToken);

    public Task<PaymentState> Cancel(Guid reference, CancellationToken cancellationToken)
    {
        Cancelled.Add(reference);
        return OnCancel is { } state ? Task.FromResult(state) : _inner.Cancel(reference, cancellationToken);
    }

    public Task<bool> Refund(Guid reference, CancellationToken cancellationToken)
    {
        Refunded.Add(reference);
        return Task.FromResult(AcceptsRefunds);
    }

    public void Approve(Guid reference) => _inner.Approve(reference);
}
