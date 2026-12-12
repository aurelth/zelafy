using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Despachante de consultas. Não conhece nada do lado dos comandos: a regra de arquitetura
/// garante que quem só consulta não consegue alterar estado por aqui.
/// </summary>
internal sealed class QueryDispatcher(IServiceProvider services) : IQueryDispatcher
{
    public Task<Result<TResponse>> Dispatch<TResponse>(
        IQuery<TResponse> query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return InvokerCache<QueryInvoker<TResponse>>
            .For(query.GetType(), typeof(QueryInvoker<,>), typeof(TResponse))
            .Invoke(query, services, cancellationToken);
    }
}
