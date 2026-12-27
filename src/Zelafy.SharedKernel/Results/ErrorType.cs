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

    /// <summary>Algo de que a resposta depende está fora do ar: tentar de novo daqui a pouco pode dar certo.</summary>
    Unavailable,
}
