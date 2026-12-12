using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>Envia consultas ao handler correspondente.</summary>
public interface IQueryDispatcher
{
    Task<Result<TResponse>> Dispatch<TResponse>(
        IQuery<TResponse> query,
        CancellationToken cancellationToken = default);
}
