namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Resultado de uma operação que não devolve dados. Falhas esperadas viajam como valor,
/// não como exceção.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, Error error) => throw new NotImplementedException();

    public bool IsSuccess => throw new NotImplementedException();

    public bool IsFailure => throw new NotImplementedException();

    public Error Error => throw new NotImplementedException();

    public static Result Success() => throw new NotImplementedException();

    public static Result Failure(Error error) => throw new NotImplementedException();

    public static Result<T> Success<T>(T value) => throw new NotImplementedException();

    public static Result<T> Failure<T>(Error error) => throw new NotImplementedException();
}
