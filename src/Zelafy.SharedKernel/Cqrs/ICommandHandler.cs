using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>Trata um comando sem dados de retorno. Cada comando tem exatamente um handler.</summary>
public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    Task<Result> Handle(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Trata um comando que devolve dados. Cada comando tem exatamente um handler.</summary>
public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken);
}
