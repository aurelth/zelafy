using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Http;

internal static class ResultHttpExtensions
{
    // Um Failure é um erro inesperado: o texto interno nunca vai para o cliente, só o código estável.
    private const string GenericFailureDetail = "Ocorreu um erro inesperado. Informe o código de rastreio ao suporte.";

    /// <summary>Sucesso vira 204; falha vira ProblemDetails com o status da categoria do erro.</summary>
    public static IResult ToHttpResult(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.IsSuccess ? Results.NoContent() : new ErrorHttpResult(result.Error);
    }

    /// <summary>Sucesso vira 200 com o valor (ou o que <paramref name="onSuccess"/> montar); falha, como em <see cref="ToHttpResult(Result)"/>.</summary>
    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsFailure)
        {
            return new ErrorHttpResult(result.Error);
        }

        return onSuccess is null ? Results.Ok(result.Value) : onSuccess(result.Value);
    }

    private sealed class ErrorHttpResult(Error error) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            ArgumentNullException.ThrowIfNull(httpContext);

            var detail = error.Type == ErrorType.Failure ? GenericFailureDetail : error.Description;

            return ProblemResponse.WriteAsync(
                httpContext,
                ErrorHttpMapping.StatusCodeOf(error.Type),
                error.Code,
                detail,
                FieldErrorsOf(error));
        }

        // O formato padrão do ASP.NET: campo -> mensagens. Um erro do pedido inteiro usa a chave vazia.
        private static Dictionary<string, string[]>? FieldErrorsOf(Error error)
            => error.Details.Count == 0
                ? null
                : error.Details
                    .GroupBy(detail => detail.Field)
                    .ToDictionary(group => group.Key, group => group.Select(detail => detail.Message).ToArray());
    }
}
