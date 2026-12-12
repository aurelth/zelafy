using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

/// <summary>
/// Envolve o handler de um comando em uma transação: confirma se o resultado for sucesso e desfaz se for
/// falha ou exceção. Só vale para comandos; uma consulta nunca recebe este comportamento.
/// </summary>
internal sealed class TransactionBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : IBaseCommand
    where TResult : IResult<TResult>
{
    private readonly IAtomicWork _atomicWork;

    public TransactionBehavior(IAtomicWork atomicWork)
    {
        ArgumentNullException.ThrowIfNull(atomicWork);

        _atomicWork = atomicWork;
    }

    public async Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        // Se abrir falhar, não há o que desfazer: fica fora do try.
        await _atomicWork.Begin(cancellationToken);

        var committed = false;
        try
        {
            var result = await next();
            if (result.IsSuccess)
            {
                await _atomicWork.Commit(cancellationToken);
                committed = true;
            }

            return result;
        }
        finally
        {
            if (!committed)
            {
                // Falha, exceção do handler ou do Commit. O token é o None de propósito: um pedido cancelado
                // não pode impedir o desfazer, senão a transação ficaria aberta.
                await _atomicWork.Rollback(CancellationToken.None);
            }
        }
    }
}
