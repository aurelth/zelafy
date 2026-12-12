using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>Chama o próximo passo do pipeline (outro comportamento ou, por fim, o handler).</summary>
public delegate Task<TResult> RequestHandlerDelegate<TResult>();

/// <summary>
/// Passo que envolve o handler de um comando ou de uma consulta: validação, log, transação etc.
/// Os comportamentos rodam na ordem em que foram registrados, do mais externo ao mais interno.
/// Um comportamento pode devolver um resultado sem chamar <paramref name="next"/> (curto-circuito).
/// </summary>
/// <typeparam name="TRequest">Comando ou consulta tratado.</typeparam>
/// <typeparam name="TResult"><see cref="Result"/> ou <see cref="Result{T}"/>, conforme o pedido.</typeparam>
public interface IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken);
}
