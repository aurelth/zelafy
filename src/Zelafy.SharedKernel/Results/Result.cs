namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Resultado de uma operação que não devolve dados. Falhas esperadas viajam como valor,
/// não como exceção.
/// </summary>
public class Result : IResult<Result>
{
    protected Result(bool isSuccess, Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        // Sucesso sem erro e falha com erro: qualquer outra combinação é um bug de quem chamou.
        if (isSuccess && error != Error.None)
        {
            throw new ArgumentException("Um resultado de sucesso não pode carregar um erro.", nameof(error));
        }

        if (!isSuccess && error == Error.None)
        {
            throw new ArgumentException("Um resultado de falha precisa de um erro.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error Error { get; }

    static Result IResult<Result>.FromError(Error error) => throw new NotImplementedException();

    public static Result Success() => new(isSuccess: true, Error.None);

    public static Result Failure(Error error) => new(isSuccess: false, error);

    public static Result<T> Success<T>(T value) => new(value, isSuccess: true, Error.None);

    public static Result<T> Failure<T>(Error error) => new(default, isSuccess: false, error);
}
