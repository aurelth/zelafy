namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Cria, uma única vez por tipo de pedido, o "invocador" genérico que chama o handler sem reflexão.
/// A reflexão acontece só aqui; depois o despachante usa o invocador guardado em cache.
/// </summary>
internal static class InvokerFactory
{
    public static TInvoker Create<TInvoker>(Type openGenericInvoker, params Type[] typeArguments)
        where TInvoker : class
        => (TInvoker)Activator.CreateInstance(openGenericInvoker.MakeGenericType(typeArguments))!;
}
