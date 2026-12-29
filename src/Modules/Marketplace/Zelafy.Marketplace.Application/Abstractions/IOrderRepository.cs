using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.Marketplace.Application.Abstractions;

/// <summary>Os pedidos no banco. Toda leitura é de uma pessoa só: o pedido de outra é como se não existisse.</summary>
public interface IOrderRepository
{
    /// <summary>Faz os envios e os cancelamentos da mesma pessoa passarem um de cada vez até o fim da transação.</summary>
    Task Lock(Guid clientId, CancellationToken cancellationToken);

    Task<Order?> Find(Guid clientId, Guid orderId, CancellationToken cancellationToken);

    /// <summary>Se já existe um pedido com esse id, de quem for.</summary>
    Task<bool> Exists(Guid orderId, CancellationToken cancellationToken);

    Task<int> CountOpen(Guid clientId, CancellationToken cancellationToken);

    /// <summary>Os pedidos da pessoa: os cancelados por último e, em cada grupo, do mais novo ao mais antigo, até o limite.</summary>
    Task<IReadOnlyList<Order>> List(Guid clientId, int limit, CancellationToken cancellationToken);

    /// <summary>As fotos do pedido, na ordem.</summary>
    Task<IReadOnlyList<OrderPhoto>> ListPhotos(Guid orderId, CancellationToken cancellationToken);

    Task Add(Order order, IReadOnlyList<OrderPhoto> photos, CancellationToken cancellationToken);

    /// <summary>Grava o cancelamento e tira as fotos.</summary>
    Task Cancel(Order order, CancellationToken cancellationToken);
}
