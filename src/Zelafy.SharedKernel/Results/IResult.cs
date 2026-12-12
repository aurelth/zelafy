namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Contrato comum de <see cref="Result"/> e <see cref="Result{T}"/>. Permite escrever uma só vez o código
/// que vale para os dois (como os decoradores do pipeline), inclusive criar uma falha do tipo certo.
/// </summary>
/// <typeparam name="TSelf">O próprio tipo de resultado (<c>Result</c> ou <c>Result&lt;T&gt;</c>).</typeparam>
public interface IResult<TSelf>
    where TSelf : IResult<TSelf>
{
    bool IsSuccess { get; }

    bool IsFailure { get; }

    Error Error { get; }

    /// <summary>Cria uma falha do tipo <typeparamref name="TSelf"/> a partir do erro.</summary>
    static abstract TSelf FromError(Error error);
}
