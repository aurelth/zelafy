using FluentValidation;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

internal sealed class ValidationBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
        => ArgumentNullException.ThrowIfNull(validators);

    public Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
        => throw new NotImplementedException();
}
