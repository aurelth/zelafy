using FluentValidation;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs.Behaviors;

/// <summary>
/// Roda os validadores do pedido antes de tudo o que vem por dentro (transação e handler). Se algum campo
/// for inválido, devolve uma falha de validação com os problemas por campo, sem chamar o próximo passo.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    private readonly IValidator<TRequest>[] _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        ArgumentNullException.ThrowIfNull(validators);

        _validators = [.. validators];
    }

    public async Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        if (_validators.Length == 0)
        {
            return await next();
        }

        var details = new List<ErrorDetail>();

        // Um de cada vez: um validador pode usar o banco, que não aceita uso em paralelo no mesmo escopo.
        // Cada validador recebe o próprio contexto, senão as falhas do anterior apareceriam duas vezes.
        foreach (var validator in _validators)
        {
            var result = await validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken);

            // Só campo, código e mensagem: nunca o valor informado, que pode ser dado pessoal.
            details.AddRange(result.Errors.Select(
                failure => new ErrorDetail(failure.PropertyName, failure.ErrorCode, failure.ErrorMessage)));
        }

        return details.Count == 0
            ? await next()
            : TResult.FromError(Error.Validation("validation.failed", "Os dados informados são inválidos.", details));
    }
}
