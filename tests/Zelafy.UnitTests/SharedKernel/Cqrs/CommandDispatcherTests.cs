using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

public class CommandDispatcherTests
{
    [Fact]
    public async Task Dispatch_WithResponse_ReturnsTheHandlerResult()
    {
        using var host = new TestHost();
        var id = Guid.NewGuid();

        var result = await host.Commands.Dispatch(new CreateThing(id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
    }

    [Fact]
    public async Task Dispatch_WithoutResponse_RunsTheHandler()
    {
        using var host = new TestHost();

        var result = await host.Commands.Dispatch(new RenameThing("new name"));

        result.IsSuccess.Should().BeTrue();
        host.Recorder.RenamedTo.Should().Be("new name");
    }

    [Fact]
    public async Task Dispatch_WhenTheHandlerFails_ReturnsTheFailureAsAValue()
    {
        using var host = new TestHost();

        var result = await host.Commands.Dispatch(new RejectedCommand());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(RejectedCommandHandler.Rejection);
    }

    [Fact]
    public async Task Dispatch_PassesTheCancellationTokenToTheHandler()
    {
        using var host = new TestHost();
        using var source = new CancellationTokenSource();

        await host.Commands.Dispatch(new CreateThing(Guid.NewGuid()), source.Token);

        host.Recorder.LastToken.Should().Be(source.Token);
    }

    [Fact]
    public async Task Dispatch_WhenTheHandlerThrows_PropagatesTheOriginalException()
    {
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch(new ExplodingCommand());

        await act.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("boom");
    }

    [Fact]
    public async Task Dispatch_WithACommandThatAcceptsTwoResponseTypes_UsesTheHandlerOfTheRequestedResponse()
    {
        using var host = new TestHost();
        var command = new DualResponseCommand();

        var asNumber = await host.Commands.Dispatch<int>(command);
        var asText = await host.Commands.Dispatch<string>(command);
        var asNumberAgain = await host.Commands.Dispatch<int>(command);

        asNumber.Value.Should().Be(7);
        asText.Value.Should().Be("seven");
        asNumberAgain.Value.Should().Be(7);
    }

    [Fact]
    public async Task Dispatch_WithoutARegisteredHandler_Throws()
    {
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch(new UnhandledCommand());

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Dispatch_WithNullCommandWithResponse_Throws()
    {
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch((ICommand<int>)null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task Dispatch_WithNullCommandWithoutResponse_Throws()
    {
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch((ICommand)null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
