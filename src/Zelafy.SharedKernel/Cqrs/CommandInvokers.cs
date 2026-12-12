using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

internal abstract class CommandInvoker
{
    public abstract Task<Result> Invoke(ICommand command, IServiceProvider services, CancellationToken cancellationToken);
}

internal sealed class CommandInvoker<TCommand> : CommandInvoker
    where TCommand : ICommand
{
    public override Task<Result> Invoke(ICommand command, IServiceProvider services, CancellationToken cancellationToken)
        => HandlerResolution.Resolve<ICommandHandler<TCommand>>(services, typeof(TCommand))
            .Handle((TCommand)command, cancellationToken);
}

internal abstract class CommandWithResponseInvoker<TResponse>
{
    public abstract Task<Result<TResponse>> Invoke(
        ICommand<TResponse> command,
        IServiceProvider services,
        CancellationToken cancellationToken);
}

internal sealed class CommandWithResponseInvoker<TCommand, TResponse> : CommandWithResponseInvoker<TResponse>
    where TCommand : ICommand<TResponse>
{
    public override Task<Result<TResponse>> Invoke(
        ICommand<TResponse> command,
        IServiceProvider services,
        CancellationToken cancellationToken)
        => HandlerResolution.Resolve<ICommandHandler<TCommand, TResponse>>(services, typeof(TCommand))
            .Handle((TCommand)command, cancellationToken);
}
