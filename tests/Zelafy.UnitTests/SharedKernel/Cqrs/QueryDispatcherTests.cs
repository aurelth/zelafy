using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

public class QueryDispatcherTests
{
    [Fact]
    public async Task Dispatch_ReturnsTheHandlerResult()
    {
        using var host = new TestHost();
        var id = Guid.NewGuid();

        var result = await host.Queries.Dispatch(new GetThingName(id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be($"thing-{id}");
    }

    [Fact]
    public async Task Dispatch_WhenTheHandlerFails_ReturnsTheFailureAsAValue()
    {
        using var host = new TestHost();

        var result = await host.Queries.Dispatch(new RejectedQuery());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(RejectedQueryHandler.Rejection);
    }

    [Fact]
    public async Task Dispatch_PassesTheCancellationTokenToTheHandler()
    {
        using var host = new TestHost();
        using var source = new CancellationTokenSource();

        await host.Queries.Dispatch(new GetThingName(Guid.NewGuid()), source.Token);

        host.Recorder.LastToken.Should().Be(source.Token);
    }

    [Fact]
    public async Task Dispatch_ResolvesTheHandlerFromTheCurrentScope()
    {
        using var host = new TestHost();

        var result = await host.Queries.Dispatch(new GetScopeId());

        result.Value.Should().Be(host.ScopeId);
    }

    [Fact]
    public async Task Dispatch_WhenTheHandlerThrows_PropagatesTheOriginalException()
    {
        using var host = new TestHost();

        var act = () => host.Queries.Dispatch(new ExplodingQuery());

        await act.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("boom");
    }

    [Fact]
    public async Task Dispatch_WithoutARegisteredHandler_Throws()
    {
        using var host = new TestHost();

        var act = () => host.Queries.Dispatch(new UnhandledQuery());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Dispatch_WithNullQuery_Throws()
    {
        using var host = new TestHost();

        var act = () => host.Queries.Dispatch((IQuery<int>)null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
