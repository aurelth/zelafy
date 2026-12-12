using System.Collections.Concurrent;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Despachante de comandos. É registrado por escopo e recebe o <see cref="IServiceProvider"/> do escopo,
/// então o handler vive e morre junto com a requisição.
/// </summary>
internal sealed class CommandDispatcher(IServiceProvider services) : ICommandDispatcher
{
    private static readonly ConcurrentDictionary<Type, CommandInvoker> Invokers = new();

    public Task<Result> Dispatch(ICommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var invoker = Invokers.GetOrAdd(
            command.GetType(),
            static type => InvokerFactory.Create<CommandInvoker>(typeof(CommandInvoker<>), type));

        return invoker.Invoke(command, services, cancellationToken);
    }

    public Task<Result<TResponse>> Dispatch<TResponse>(
        ICommand<TResponse> command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var invoker = InvokersFor<TResponse>.Cache.GetOrAdd(
            command.GetType(),
            static type => InvokerFactory.Create<CommandWithResponseInvoker<TResponse>>(
                typeof(CommandWithResponseInvoker<,>),
                type,
                typeof(TResponse)));

        return invoker.Invoke(command, services, cancellationToken);
    }

    // Um cache por tipo de resposta: um mesmo comando nunca mistura invocadores de respostas diferentes.
    private static class InvokersFor<TResponse>
    {
        public static readonly ConcurrentDictionary<Type, CommandWithResponseInvoker<TResponse>> Cache = new();
    }
}
