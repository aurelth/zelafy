using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

// Tipo de exemplo (fora da solução): prova que a regra aceita um handler de consulta que só lê.

namespace Zelafy.ArchTests.Fixtures.Compliant;

internal sealed record SampleQuery : IQuery<int>;

internal sealed class CompliantQueryHandler : IQueryHandler<SampleQuery, int>
{
    public Task<Result<int>> Handle(SampleQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(1));
}
