namespace Zelafy.SharedKernel.Results;

/// <summary>
/// Categoria do erro. A camada de API a traduz para o status HTTP correspondente.
/// </summary>
public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
}
