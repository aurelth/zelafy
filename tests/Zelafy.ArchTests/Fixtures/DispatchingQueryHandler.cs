using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

// Tipo de exemplo (fora da solução): uma consulta que despacha comando, o que a regra proíbe.

namespace Zelafy.ArchTests.Fixtures.DispatchingCommands;

internal sealed record SampleCommand : ICommand;

internal sealed record SampleQuery : IQuery<int>;

internal sealed class DispatchingQueryHandler(ICommandDispatcher commands) : IQueryHandler<SampleQuery, int>
{
    public async Task<Result<int>> Handle(SampleQuery query, CancellationToken cancellationToken)
    {
        await commands.Dispatch(new SampleCommand(), cancellationToken);
        return Result.Success(1);
    }
}
