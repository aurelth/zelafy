using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

// Tipo de exemplo (fora da solução): uma consulta que chama um handler de comando, o que a regra proíbe.

namespace Zelafy.ArchTests.Fixtures.UsingCommandHandlers;

internal sealed record SampleCommand : ICommand;

internal sealed record SampleQuery : IQuery<int>;

internal sealed class CommandHandlerQueryHandler(ICommandHandler<SampleCommand> handler)
    : IQueryHandler<SampleQuery, int>
{
    public async Task<Result<int>> Handle(SampleQuery query, CancellationToken cancellationToken)
    {
        await handler.Handle(new SampleCommand(), cancellationToken);
        return Result.Success(1);
    }
}
