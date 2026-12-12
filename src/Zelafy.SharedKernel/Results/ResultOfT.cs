namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Resultado de uma operação que devolve <typeparamref name="T"/> quando bem-sucedida.
/// </summary>
public sealed class Result<T> : Result
{
    internal Result(T? value, bool isSuccess, Error error)
        : base(isSuccess, error) => throw new NotImplementedException();

    /// <summary>Valor do sucesso. Lê-lo em uma falha é um erro de programação e lança exceção.</summary>
    public T Value => throw new NotImplementedException();

    public static implicit operator Result<T>(T value) => throw new NotImplementedException();

    public static implicit operator Result<T>(Error error) => throw new NotImplementedException();
}
