using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

internal sealed class QueryDispatcher : IQueryDispatcher
{
    public Task<Result<TResponse>> Dispatch<TResponse>(
        IQuery<TResponse> query,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}
