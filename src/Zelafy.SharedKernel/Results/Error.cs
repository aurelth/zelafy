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
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public string Code { get; }

    public string Description { get; }

    public ErrorType Type { get; }

    /// <summary>Detalhes por campo. Só um erro de validação os tem; nos demais a lista é vazia.</summary>
    public IReadOnlyList<ErrorDetail> Details => [];

    public static Error Failure(string code, string description) => Create(code, description, ErrorType.Failure);

    public static Error Validation(string code, string description) => Create(code, description, ErrorType.Validation);

    public static Error Validation(string code, string description, IReadOnlyList<ErrorDetail> details)
        => throw new NotImplementedException();

    public static Error NotFound(string code, string description) => Create(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => Create(code, description, ErrorType.Conflict);

    public static Error Unauthorized(string code, string description) => Create(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) => Create(code, description, ErrorType.Forbidden);

    // Código e descrição em branco só existem em Error.None; um erro de verdade sempre os tem.
    private static Error Create(string code, string description, ErrorType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        return new Error(code, description, type);
    }
}
