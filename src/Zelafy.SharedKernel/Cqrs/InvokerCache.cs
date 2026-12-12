using System.Collections.Concurrent;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Guarda, um por tipo de pedido, o "invocador" genérico que chama o handler sem reflexão. A reflexão acontece
/// só na primeira vez de cada pedido; depois o despachante usa o invocador do cache. Há um cache por tipo de
/// invocador fechado (por exemplo, um por tipo de resposta), então pedidos de respostas diferentes nunca se misturam.
/// </summary>
internal static class InvokerCache<TInvoker>
    where TInvoker : class
{
    private static readonly ConcurrentDictionary<Type, TInvoker> Invokers = new();

    /// <param name="requestType">Tipo do comando ou da consulta.</param>
    /// <param name="openGenericInvoker">Invocador genérico aberto, como <c>QueryInvoker&lt;,&gt;</c>.</param>
    /// <param name="responseType">Tipo da resposta, quando o invocador também a recebe como argumento de tipo.</param>
    public static TInvoker For(Type requestType, Type openGenericInvoker, Type? responseType = null)
        => Invokers.GetOrAdd(
            requestType,
            static (type, state) => Create(type, state.OpenGenericInvoker, state.ResponseType),
            (OpenGenericInvoker: openGenericInvoker, ResponseType: responseType));

    private static TInvoker Create(Type requestType, Type openGenericInvoker, Type? responseType)
    {
        Type[] typeArguments = responseType is null ? [requestType] : [requestType, responseType];
        return (TInvoker)Activator.CreateInstance(openGenericInvoker.MakeGenericType(typeArguments))!;
    }
}
