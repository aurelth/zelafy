using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Http;

internal static class ErrorHttpMapping
{
    /// <summary>O status HTTP de cada categoria de erro. Uma categoria nova sem entrada aqui vira 500 (e falha no teste).</summary>
    public static int StatusCodeOf(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
