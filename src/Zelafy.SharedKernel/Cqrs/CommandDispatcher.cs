using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Despachante de comandos. É registrado por escopo e recebe o <see cref="IServiceProvider"/> do escopo,
/// então o handler e os comportamentos do pipeline vivem e morrem junto com a requisição.
/// </summary>
internal sealed class CommandDispatcher(IServiceProvider services) : ICommandDispatcher
{
    public Task<Result> Dispatch(ICommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return InvokerCache<CommandInvoker>
            .For(command.GetType(), typeof(CommandInvoker<>))
            .Invoke(command, services, cancellationToken);
    }

    public Task<Result<TResponse>> Dispatch<TResponse>(
        ICommand<TResponse> command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return InvokerCache<CommandWithResponseInvoker<TResponse>>
            .For(command.GetType(), typeof(CommandWithResponseInvoker<,>), typeof(TResponse))
            .Invoke(command, services, cancellationToken);
    }
}
