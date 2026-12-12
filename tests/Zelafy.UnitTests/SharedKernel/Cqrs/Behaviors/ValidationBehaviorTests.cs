using FluentValidation;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Cqrs.Behaviors;
using Zelafy.SharedKernel.Results;
using static Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors.BehaviorHelpers;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

public class ValidationBehaviorTests
{
    private readonly CallLog _log = new();

    [Fact]
    public async Task Handle_WithoutValidators_CallsTheNextStep()
    {
        var behavior = new ValidationBehavior<ProbeCommand, Result>([]);
        var expected = Result.Success();

        var result = await behavior.Handle(new ProbeCommand(), Next(_log, expected), CancellationToken.None);

        result.Should().BeSameAs(expected);
        _log.Calls.Should().Equal("next");
    }

    [Fact]
    public async Task Handle_WithAValidRequest_CallsTheNextStep()
    {
        var expected = Result.Success(Guid.NewGuid());

        var result = await PersonBehavior().Handle(
            new RegisterPerson("Ana", "valor"),
            Next(_log, expected),
            CancellationToken.None);

        result.Should().BeSameAs(expected);
        _log.Calls.Should().Equal("next");
    }

    [Fact]
    public async Task Handle_WithAnInvalidRequest_ReturnsAValidationFailureWithoutCallingTheNextStep()
    {
        var result = await PersonBehavior().Handle(
            new RegisterPerson("", ""),
            Next(_log, Result.Success(Guid.NewGuid())),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("validation.failed");
        _log.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_CollectsTheFailuresOfEveryValidatorByField()
    {
        var result = await PersonBehavior().Handle(
            new RegisterPerson("", ""),
            Next(_log, Result.Success(Guid.NewGuid())),
            CancellationToken.None);

        result.Error.Details.Should().Equal(
            new ErrorDetail("Name", "name.required", "O nome é obrigatório."),
            new ErrorDetail("Secret", "secret.required", "O segredo é obrigatório."));
    }

    [Fact]
    public async Task Handle_ReportsTheCodeAndMessageOfEachRule()
    {
        var result = await PersonBehavior().Handle(
            new RegisterPerson("abcdefghijk", "valor"),
            Next(_log, Result.Success(Guid.NewGuid())),
            CancellationToken.None);

        result.Error.Details.Should().Equal(
            new ErrorDetail("Name", "name.too_long", "O nome tem no máximo 10 caracteres."));
    }

    [Fact]
    public async Task Handle_ReportsARuleOfTheWholeRequestWithAnEmptyField()
    {
        var behavior = new ValidationBehavior<ProbeCommand, Result>([new ProbeCommandValidator()]);

        var result = await behavior.Handle(new ProbeCommand(), Next(_log, Result.Success()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Details.Should().Equal(new ErrorDetail(string.Empty, "probe.invalid", "O pedido é inválido."));
        _log.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_RunsTheValidatorsOneAtATime()
    {
        // Validadores podem usar um DbContext, que não aceita uso em paralelo.
        var probe = new ValidatorProbe();
        var behavior = new ValidationBehavior<RegisterPerson, Result<Guid>>(
            [new SlowValidator(probe), new SlowValidator(probe)]);

        await behavior.Handle(new RegisterPerson("Ana", "valor"), Next(_log, Result.Success(Guid.NewGuid())), CancellationToken.None);

        probe.MaxActive.Should().Be(1);
    }

    [Fact]
    public async Task Handle_PassesTheCancellationTokenToTheValidators()
    {
        var probe = new ValidatorProbe();
        var behavior = new ValidationBehavior<RegisterPerson, Result<Guid>>([new SlowValidator(probe)]);
        using var source = new CancellationTokenSource();

        await behavior.Handle(new RegisterPerson("Ana", "valor"), Next(_log, Result.Success(Guid.NewGuid())), source.Token);

        probe.LastToken.Should().Be(source.Token);
    }

    [Fact]
    public async Task Handle_WhenAValidatorThrows_PropagatesTheExceptionWithoutCallingTheNextStep()
    {
        var behavior = new ValidationBehavior<RegisterPerson, Result<Guid>>([new ThrowingValidator()]);

        var act = () => behavior.Handle(
            new RegisterPerson("Ana", "valor"),
            Next(_log, Result.Success(Guid.NewGuid())),
            CancellationToken.None);

        await act.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("validator boom");
        _log.Calls.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_WithoutValidators_Throws()
    {
        var act = () => new ValidationBehavior<ProbeCommand, Result>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    private static ValidationBehavior<RegisterPerson, Result<Guid>> PersonBehavior()
        => new([new RegisterPersonNameValidator(), new RegisterPersonSecretValidator()]);
}
