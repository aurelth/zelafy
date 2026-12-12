using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Results;

public class ResultTests
{
    private static Error SomeError => Error.NotFound("thing.not_found", "Thing not found.");

    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Failure_ExposesTheError()
    {
        var result = Result.Failure(SomeError);

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(SomeError);
    }

    [Fact]
    public void Failure_WithNoError_Throws()
    {
        var act = () => Result.Failure(Error.None);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Failure_WithNullError_Throws()
    {
        var act = () => Result.Failure(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void FailureWithValueType_WithNullError_Throws()
    {
        var act = () => Result.Failure<int>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Success_CarryingAnError_Throws()
    {
        // O construtor de Result<T> é interno (os testes o enxergam): o caminho público nunca monta essa combinação.
        var act = () => new Result<int>(1, isSuccess: true, SomeError);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SuccessWithValue_ExposesTheValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.Error.Should().Be(Error.None);
        result.Value.Should().Be(42);
    }

    [Fact]
    public void FailureWithValueType_ExposesTheError()
    {
        var result = Result.Failure<int>(SomeError);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(SomeError);
    }

    [Fact]
    public void FailureWithValueType_WithNoError_Throws()
    {
        var act = () => Result.Failure<int>(Error.None);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Value_OnFailure_Throws()
    {
        var result = Result.Failure<int>(SomeError);

        var act = () => result.Value;

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ImplicitConversion_FromValue_IsSuccess()
    {
        Result<string> result = "ok";

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("ok");
    }

    [Fact]
    public void ImplicitConversion_FromError_IsFailure()
    {
        Result<string> result = SomeError;

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(SomeError);
    }
}
