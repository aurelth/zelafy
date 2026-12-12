namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Erro de negócio ou de aplicação, identificado por um <see cref="Code"/> estável
/// (na camada de API ele vira o campo "code" do ProblemDetails).
/// </summary>
public sealed record Error
{
    private Error(string code, string description, ErrorType type)
    {
        Code = code;
        Description = description;
        Type = type;
    }

    /// <summary>Ausência de erro. Só um resultado de sucesso carrega este valor.</summary>
    public static Error None => throw new NotImplementedException();

    public string Code { get; }

    public string Description { get; }

    public ErrorType Type { get; }

    public static Error Failure(string code, string description) => throw new NotImplementedException();

    public static Error Validation(string code, string description) => throw new NotImplementedException();

    public static Error NotFound(string code, string description) => throw new NotImplementedException();

    public static Error Conflict(string code, string description) => throw new NotImplementedException();

    public static Error Unauthorized(string code, string description) => throw new NotImplementedException();

    public static Error Forbidden(string code, string description) => throw new NotImplementedException();
}
