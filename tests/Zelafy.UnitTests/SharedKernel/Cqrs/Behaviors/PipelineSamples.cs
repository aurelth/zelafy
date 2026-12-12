using FluentValidation;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

// Pedidos, validadores, handlers e comportamentos de exemplo, genéricos de propósito.

internal sealed record ProbeCommand : ICommand;

internal sealed record ProbeQuery : IQuery<int>;

internal sealed record FailingCommand : ICommand;

internal sealed record TelemetryCommand : ICommand;

internal sealed record TelemetryQuery : IQuery<int>;

/// <summary>Comando com um campo sensível (<see cref="Secret"/>), para provar que o log nunca o mostra.</summary>
internal sealed record RegisterPerson(string Name, string Secret) : ICommand<Guid>;

internal sealed class RegisterPersonNameValidator : AbstractValidator<RegisterPerson>
{
    public RegisterPersonNameValidator()
    {
        RuleFor(command => command.Name).NotEmpty()
            .WithErrorCode("name.required").WithMessage("O nome é obrigatório.");
        RuleFor(command => command.Name).MaximumLength(10)
            .WithErrorCode("name.too_long").WithMessage("O nome tem no máximo 10 caracteres.");
    }
}

internal sealed class RegisterPersonSecretValidator : AbstractValidator<RegisterPerson>
{
    public RegisterPersonSecretValidator()
        => RuleFor(command => command.Secret).NotEmpty()
            .WithErrorCode("secret.required").WithMessage("O segredo é obrigatório.");
}

/// <summary>Regra do pedido inteiro (sem campo), sempre violada.</summary>
internal sealed class ProbeCommandValidator : AbstractValidator<ProbeCommand>
{
    public ProbeCommandValidator()
        => RuleFor(command => command).Must(_ => false)
            .WithErrorCode("probe.invalid").WithMessage("O pedido é inválido.");
}

/// <summary>Conta quantos validadores rodam ao mesmo tempo e guarda o último token recebido.</summary>
internal sealed class ValidatorProbe
{
    private int _active;

    public int MaxActive { get; private set; }

    public CancellationToken LastToken { get; private set; }

    public async Task<bool> Run(CancellationToken cancellationToken)
    {
        LastToken = cancellationToken;
        MaxActive = Math.Max(MaxActive, Interlocked.Increment(ref _active));
        await Task.Delay(20, CancellationToken.None);
        Interlocked.Decrement(ref _active);
        return true;
    }
}

internal sealed class SlowValidator : AbstractValidator<RegisterPerson>
{
    public SlowValidator(ValidatorProbe probe)
        => RuleFor(command => command.Name).MustAsync((_, cancellationToken) => probe.Run(cancellationToken));
}

internal sealed class ThrowingValidator : AbstractValidator<RegisterPerson>
{
    public ThrowingValidator()
        => RuleFor(command => command.Name).Must(_ => throw new InvalidOperationException("validator boom"));
}

internal sealed class RegisterPersonHandler(CallLog log) : ICommandHandler<RegisterPerson, Guid>
{
    public Task<Result<Guid>> Handle(RegisterPerson command, CancellationToken cancellationToken)
    {
        log.Add("handler", cancellationToken);
        return Task.FromResult(Result.Success(Guid.NewGuid()));
    }
}

internal sealed class ProbeCommandHandler(CallLog log) : ICommandHandler<ProbeCommand>
{
    public Task<Result> Handle(ProbeCommand command, CancellationToken cancellationToken)
    {
        log.Add("handler", cancellationToken);
        return Task.FromResult(Result.Success());
    }
}

internal sealed class FailingCommandHandler(CallLog log) : ICommandHandler<FailingCommand>
{
    public static readonly Error Rejection = Error.Conflict("thing.conflict", "The thing conflicts.");

    public Task<Result> Handle(FailingCommand command, CancellationToken cancellationToken)
    {
        log.Add("handler", cancellationToken);
        return Task.FromResult(Result.Failure(Rejection));
    }
}

internal sealed class ProbeQueryHandler(CallLog log) : IQueryHandler<ProbeQuery, int>
{
    public Task<Result<int>> Handle(ProbeQuery query, CancellationToken cancellationToken)
    {
        log.Add("handler", cancellationToken);
        return Task.FromResult(Result.Success(1));
    }
}

/// <summary>Comportamento que anota o antes e o depois, com o nome que a subclasse escolhe.</summary>
internal abstract class RecordingBehavior<TRequest, TResult>(CallLog log, string name) : IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    public async Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        log.Add($"{name}:before");
        var result = await next();
        log.Add($"{name}:after");
        return result;
    }
}

internal sealed class FirstBehavior<TRequest, TResult>(CallLog log) : RecordingBehavior<TRequest, TResult>(log, "first")
    where TResult : IResult<TResult>;

internal sealed class SecondBehavior<TRequest, TResult>(CallLog log) : RecordingBehavior<TRequest, TResult>(log, "second")
    where TResult : IResult<TResult>;

/// <summary>Devolve uma falha sem chamar o próximo passo.</summary>
internal sealed class ShortCircuitBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TResult : IResult<TResult>
{
    public static readonly Error Stopped = Error.Forbidden("pipeline.stopped", "Stopped by a behavior.");

    public Task<TResult> Handle(TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
        => Task.FromResult(TResult.FromError(Stopped));
}

internal static class PipelineSamples
{
    public static readonly Type[] Types =
    [
        typeof(RegisterPersonHandler),
        typeof(ProbeCommandHandler),
        typeof(FailingCommandHandler),
        typeof(ProbeQueryHandler),
        typeof(RegisterPersonNameValidator),
        typeof(RegisterPersonSecretValidator),
    ];
}

internal static class BehaviorHelpers
{
    /// <summary>Próximo passo que anota "next" e devolve o resultado dado.</summary>
    public static RequestHandlerDelegate<TResult> Next<TResult>(CallLog log, TResult result)
        => () =>
        {
            log.Add("next");
            return Task.FromResult(result);
        };

    /// <summary>Próximo passo que anota "next" e lança a exceção dada.</summary>
    public static RequestHandlerDelegate<TResult> Throwing<TResult>(CallLog log, Exception exception)
        => () =>
        {
            log.Add("next");
            throw exception;
        };

    public static Error ErrorOf(ErrorType type) => type switch
    {
        ErrorType.Validation => Error.Validation("thing.invalid", "The thing is invalid."),
        ErrorType.NotFound => Error.NotFound("thing.not_found", "The thing was not found."),
        ErrorType.Conflict => Error.Conflict("thing.conflict", "The thing conflicts."),
        ErrorType.Unauthorized => Error.Unauthorized("thing.unauthorized", "Not authenticated."),
        ErrorType.Forbidden => Error.Forbidden("thing.forbidden", "Not allowed."),
        _ => Error.Failure("thing.failed", "The thing failed."),
    };
}
