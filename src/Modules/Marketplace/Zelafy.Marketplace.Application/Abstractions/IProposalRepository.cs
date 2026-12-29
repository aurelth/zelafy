using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Application.Abstractions;

/// <summary>
/// As propostas no banco, e os pedidos como um profissional os procura. Aqui a leitura de um pedido não olha de quem ele é:
/// quem chama confere se o profissional pode vê-lo.
/// </summary>
public interface IProposalRepository
{
    Task<Order?> FindOrder(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Os pedidos que recebem propostas (<see cref="Order.TakesProposals"/>), de um desses serviços e cidades (código do
    /// IBGE), sem os da própria pessoa nem aqueles em que ela já tem proposta enviada. Do mais novo ao mais antigo.
    /// </summary>
    Task<IReadOnlyList<OpenOrder>> ListOpenOrders(
        Guid professionalId,
        IReadOnlyList<string> services,
        IReadOnlyList<int> cities,
        DateTimeOffset now,
        int limit,
        CancellationToken cancellationToken);

    Task<Proposal?> Find(Guid proposalId, CancellationToken cancellationToken);

    /// <summary>A proposta enviada (não retirada) do profissional nesse pedido.</summary>
    Task<Proposal?> FindSent(Guid orderId, Guid professionalId, CancellationToken cancellationToken);

    /// <summary>A proposta contratada desse pedido.</summary>
    Task<Proposal?> FindHired(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Se o pedido já recebeu alguma proposta, mesmo que retirada depois.</summary>
    Task<bool> HadAny(Guid orderId, CancellationToken cancellationToken);

    /// <summary>As propostas que o profissional enviou e não retirou, com o pedido de cada uma, da mais nova à mais antiga.</summary>
    Task<IReadOnlyList<ProposalOfOrder>> ListSent(Guid professionalId, int limit, CancellationToken cancellationToken);

    /// <summary>As propostas que o cliente vê (<see cref="Proposal.IsOffered"/>) em cada um desses pedidos, da mais antiga à mais nova.</summary>
    Task<IReadOnlyList<Proposal>> ListOffered(IReadOnlyList<Guid> orderIds, DateTimeOffset now, CancellationToken cancellationToken);

    Task Add(Proposal proposal, CancellationToken cancellationToken);

    /// <summary>Grava a retirada.</summary>
    Task Withdraw(Proposal proposal, CancellationToken cancellationToken);
}

/// <summary>Um pedido da lista do profissional e quantas fotos ele tem.</summary>
public sealed record OpenOrder(Order Order, int Photos);

public sealed record ProposalOfOrder(Proposal Proposal, Order Order);
