using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>Trata uma consulta. Cada consulta tem exatamente um handler.</summary>
public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken);
}
