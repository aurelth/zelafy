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
        => RequestPipeline.Execute<ICommandHandler<TCommand>, TCommand, Result>(
            (TCommand)command,
            static (handler, request, token) => handler.Handle(request, token),
            services,
            cancellationToken);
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
        => RequestPipeline.Execute<ICommandHandler<TCommand, TResponse>, TCommand, Result<TResponse>>(
            (TCommand)command,
            static (handler, request, token) => handler.Handle(request, token),
            services,
            cancellationToken);
}
