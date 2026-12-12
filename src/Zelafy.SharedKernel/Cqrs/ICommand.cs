namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Comando sem dados de retorno: o handler devolve <see cref="Results.Result"/>.
/// </summary>
public interface ICommand : IBaseCommand;

/// <summary>
/// Comando que devolve <typeparamref name="TResponse"/> quando bem-sucedido.
/// </summary>
/// <typeparam name="TResponse">Tipo do dado devolvido no sucesso.</typeparam>
public interface ICommand<TResponse> : IBaseCommand;
