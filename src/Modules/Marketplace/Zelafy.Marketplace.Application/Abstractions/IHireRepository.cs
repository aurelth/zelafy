using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Application.Abstractions;

/// <summary>As contratações no banco. Quem chama confere de quem é o pedido, ou quem é o profissional.</summary>
public interface IHireRepository
{
    Task<Hire?> Find(Guid hireId, CancellationToken cancellationToken);

    /// <summary>A contratação do pedido que espera o pagamento ou está paga: há no máximo uma.</summary>
    Task<Hire?> FindCurrent(Guid orderId, CancellationToken cancellationToken);

    /// <summary>A última contratação do pedido que o cliente precisa ver: à espera do pagamento, paga ou desfeita.</summary>
    Task<Hire?> FindLatest(Guid orderId, CancellationToken cancellationToken);

    /// <summary>As atuais (<see cref="FindCurrent"/>) de cada um desses pedidos.</summary>
    Task<IReadOnlyList<Hire>> ListCurrent(IReadOnlyList<Guid> orderIds, CancellationToken cancellationToken);

    /// <summary>Os serviços do profissional: os pagos, do dia mais próximo ao mais distante, e depois os desfeitos, do mais recente ao mais antigo.</summary>
    Task<IReadOnlyList<HireOfOrder>> ListJobs(Guid professionalId, int limit, CancellationToken cancellationToken);

    /// <summary>As que a rotina precisa conferir: à espera do pagamento, ou com a devolução por pedir. As mais antigas primeiro.</summary>
    Task<IReadOnlyList<Guid>> ListUnsettled(int limit, CancellationToken cancellationToken);

    Task Add(Hire hire, CancellationToken cancellationToken);

    /// <summary>Grava o que muda: o estado, o código do Pix e os instantes.</summary>
    Task Update(Hire hire, CancellationToken cancellationToken);

    /// <summary>Grava o novo estado do pedido e da proposta contratada (ou desfeita).</summary>
    Task UpdateParties(Order order, Proposal proposal, CancellationToken cancellationToken);
}

/// <summary>Uma contratação e o pedido dela.</summary>
public sealed record HireOfOrder(Hire Hire, Order Order);
