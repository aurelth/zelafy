namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Consulta: só lê, nunca altera estado. Devolve <typeparamref name="TResponse"/> quando bem-sucedida.
/// </summary>
/// <typeparam name="TResponse">Tipo do dado devolvido no sucesso.</typeparam>
public interface IQuery<TResponse>;
