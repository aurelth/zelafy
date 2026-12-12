using System.Collections.Concurrent;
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

        var invoker = InvokersFor<TResponse>.Cache.GetOrAdd(
            query.GetType(),
            static type => InvokerFactory.Create<QueryInvoker<TResponse>>(
                typeof(QueryInvoker<,>),
                type,
                typeof(TResponse)));

        return invoker.Invoke(query, services, cancellationToken);
    }

    // Um cache por tipo de resposta: uma mesma consulta nunca mistura invocadores de respostas diferentes.
    private static class InvokersFor<TResponse>
    {
        public static readonly ConcurrentDictionary<Type, QueryInvoker<TResponse>> Cache = new();
    }
}
