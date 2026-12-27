namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Erro de negócio ou de aplicação, identificado por um <see cref="Code"/> estável
/// (na camada de API ele vira o campo "code" do ProblemDetails).
/// </summary>
public sealed record Error
{
    // Declarado antes de None: os campos estáticos são inicializados na ordem do texto.
    private static readonly IReadOnlyList<ErrorDetail> NoDetails = Array.AsReadOnly<ErrorDetail>([]);

    private Error(string code, string description, ErrorType type, IReadOnlyList<ErrorDetail> details)
    {
        Code = code;
        Description = description;
        Type = type;
        Details = details;
    }

    /// <summary>Ausência de erro. Só um resultado de sucesso carrega este valor.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure, NoDetails);

    public string Code { get; }

    public string Description { get; }

    public ErrorType Type { get; }

    /// <summary>Detalhes por campo. Só um erro de validação os tem; nos demais a lista é vazia.</summary>
    public IReadOnlyList<ErrorDetail> Details { get; }

    public static Error Failure(string code, string description) => Create(code, description, ErrorType.Failure);

    public static Error Validation(string code, string description) => Create(code, description, ErrorType.Validation);

    /// <summary>Erro de validação com os problemas de cada campo. A lista é copiada: alterá-la depois não muda o erro.</summary>
    public static Error Validation(string code, string description, IReadOnlyList<ErrorDetail> details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return Create(code, description, ErrorType.Validation, Array.AsReadOnly(details.ToArray()));
    }

    public static Error NotFound(string code, string description) => Create(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => Create(code, description, ErrorType.Conflict);

    public static Error Unauthorized(string code, string description) => Create(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) => Create(code, description, ErrorType.Forbidden);

    public static Error Unavailable(string code, string description) => Create(code, description, ErrorType.Unavailable);

    // Dois erros são iguais quando têm o mesmo código, descrição, tipo e os mesmos detalhes, na mesma ordem.
    public bool Equals(Error? other)
        => other is not null
           && Code == other.Code
           && Description == other.Description
           && Type == other.Type
           && Details.SequenceEqual(other.Details);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Code);
        hash.Add(Description);
        hash.Add(Type);
        foreach (var detail in Details)
        {
            hash.Add(detail);
        }

        return hash.ToHashCode();
    }

    // Código e descrição em branco só existem em Error.None; um erro de verdade sempre os tem.
    private static Error Create(string code, string description, ErrorType type, IReadOnlyList<ErrorDetail>? details = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        return new Error(code, description, type, details ?? NoDetails);
    }
}
