using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

internal abstract class QueryInvoker<TResponse>
{
    public abstract Task<Result<TResponse>> Invoke(
        IQuery<TResponse> query,
        IServiceProvider services,
        CancellationToken cancellationToken);
}

internal sealed class QueryInvoker<TQuery, TResponse> : QueryInvoker<TResponse>
    where TQuery : IQuery<TResponse>
{
    public override Task<Result<TResponse>> Invoke(
        IQuery<TResponse> query,
        IServiceProvider services,
        CancellationToken cancellationToken)
        => RequestPipeline.Execute<IQueryHandler<TQuery, TResponse>, TQuery, Result<TResponse>>(
            (TQuery)query,
            static (handler, request, token) => handler.Handle(request, token),
            services,
            cancellationToken);
}
