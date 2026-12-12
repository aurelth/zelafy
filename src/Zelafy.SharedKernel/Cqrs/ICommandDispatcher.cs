using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Envia comandos ao handler correspondente. Quem só recebe o <see cref="IQueryDispatcher"/>
/// não consegue alterar estado por este caminho.
/// </summary>
public interface ICommandDispatcher
{
    Task<Result> Dispatch(ICommand command, CancellationToken cancellationToken = default);

    Task<Result<TResponse>> Dispatch<TResponse>(
        ICommand<TResponse> command,
        CancellationToken cancellationToken = default);
}
