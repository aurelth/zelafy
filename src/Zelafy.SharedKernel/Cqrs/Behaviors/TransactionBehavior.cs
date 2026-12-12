using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

internal sealed class TransactionBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : IBaseCommand
    where TResult : IResult<TResult>
{
    public TransactionBehavior(IAtomicWork atomicWork)
        => ArgumentNullException.ThrowIfNull(atomicWork);

    public Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
        => throw new NotImplementedException();
}
