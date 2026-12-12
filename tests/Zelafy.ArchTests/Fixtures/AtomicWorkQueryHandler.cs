using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

// Tipo de exemplo (fora da solução): uma consulta que abre transação, o que a regra proíbe.

namespace Zelafy.ArchTests.Fixtures.UsingAtomicWork;

internal sealed record SampleQuery : IQuery<int>;

internal sealed class AtomicWorkQueryHandler(IAtomicWork atomicWork) : IQueryHandler<SampleQuery, int>
{
    public async Task<Result<int>> Handle(SampleQuery query, CancellationToken cancellationToken)
    {
        await atomicWork.Begin(cancellationToken);
        return Result.Success(1);
    }
}
