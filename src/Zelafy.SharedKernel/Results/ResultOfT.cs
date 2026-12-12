namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Resultado de uma operação que devolve <typeparamref name="T"/> quando bem-sucedida.
/// </summary>
public sealed class Result<T> : Result, IResult<Result<T>>
{
    private readonly T? _value;

    internal Result(T? value, bool isSuccess, Error error)
        : base(isSuccess, error) => _value = value;

    /// <summary>Valor do sucesso. Lê-lo em uma falha é um erro de programação e lança exceção.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"O resultado é uma falha ('{Error.Code}') e não tem valor.");

    static Result<T> IResult<Result<T>>.FromError(Error error) => throw new NotImplementedException();

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure<T>(error);
}
