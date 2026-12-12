using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

internal sealed class CommandDispatcher : ICommandDispatcher
{
    public Task<Result> Dispatch(ICommand command, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<Result<TResponse>> Dispatch<TResponse>(
        ICommand<TResponse> command,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}
