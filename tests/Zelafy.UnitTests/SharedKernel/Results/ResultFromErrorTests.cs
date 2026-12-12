using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Results;

// O pipeline cria a falha do tipo certo (Result ou Result<T>) sem saber qual é, por IResult<TSelf>.FromError.
public class ResultFromErrorTests
{
    private static readonly Error Rejection = Error.NotFound("thing.not_found", "The thing was not found.");

    [Fact]
    public void FromError_OnResult_ReturnsAFailureCarryingTheError()
    {
        var result = Fail<Result>(Rejection);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Rejection);
    }

    [Fact]
    public void FromError_OnResultOfT_ReturnsAFailureOfThatType()
    {
        var result = Fail<Result<Guid>>(Rejection);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Rejection);
    }

    [Fact]
    public void FromError_OnResultOfT_DoesNotExposeAValue()
    {
        var result = Fail<Result<Guid>>(Rejection);

        var act = () => result.Value;

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void FromError_WithNoError_Throws()
    {
        var onResult = () => Fail<Result>(Error.None);
        var onResultOfT = () => Fail<Result<int>>(Error.None);

        onResult.Should().Throw<ArgumentException>();
        onResultOfT.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FromError_WithNull_Throws()
    {
        var onResult = () => Fail<Result>(null!);
        var onResultOfT = () => Fail<Result<int>>(null!);

        onResult.Should().Throw<ArgumentNullException>();
        onResultOfT.Should().Throw<ArgumentNullException>();
    }

    // Chama pela interface, como o pipeline: o tipo concreto só aparece no argumento de tipo.
    private static TResult Fail<TResult>(Error error)
        where TResult : IResult<TResult>
        => TResult.FromError(error);
}
