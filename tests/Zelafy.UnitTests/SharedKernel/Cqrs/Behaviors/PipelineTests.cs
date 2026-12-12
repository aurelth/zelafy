using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

/// <summary>O pipeline inteiro, montado pelo contêiner de DI e acionado pelos despachantes.</summary>
public class PipelineTests
{
    [Fact]
    public async Task Command_RunsTheBehaviorsInRegistrationOrderInsideTheTransaction()
    {
        using var host = new TestHost(AddOrderedBehaviors);

        var result = await host.Commands.Dispatch(new ProbeCommand());

        result.IsSuccess.Should().BeTrue();
        host.Log.Calls.Should().Equal(
            "Begin", "first:before", "second:before", "handler", "second:after", "first:after", "Commit");
    }

    [Fact]
    public async Task CommandWithAResponse_RunsTheSameChain()
    {
        using var host = new TestHost(AddOrderedBehaviors);

        var result = await host.Commands.Dispatch(new RegisterPerson("Ana", "valor"));

        result.IsSuccess.Should().BeTrue();
        host.Log.Calls.Should().Equal(
            "Begin", "first:before", "second:before", "handler", "second:after", "first:after", "Commit");
    }

    [Fact]
    public async Task Query_RunsTheBehaviorsWithoutATransaction()
    {
        using var host = new TestHost(AddOrderedBehaviors);

        var result = await host.Queries.Dispatch(new ProbeQuery());

        result.IsSuccess.Should().BeTrue();
        host.Log.Calls.Should().Equal("first:before", "second:before", "handler", "second:after", "first:after");
    }

    [Fact]
    public async Task InvalidCommand_NeverReachesTheTransactionNorTheHandler()
    {
        using var host = new TestHost();

        var result = await host.Commands.Dispatch(new RegisterPerson("", ""));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Details.Should().HaveCount(2);
        host.Log.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ValidCommand_ReachesTheHandlerAndCommits()
    {
        using var host = new TestHost();

        var result = await host.Commands.Dispatch(new RegisterPerson("Ana", "valor"));

        result.IsSuccess.Should().BeTrue();
        host.Log.Calls.Should().Equal("Begin", "handler", "Commit");
    }

    [Fact]
    public async Task CommandThatFails_RollsBackAndReturnsTheHandlerError()
    {
        using var host = new TestHost();

        var result = await host.Commands.Dispatch(new FailingCommand());

        result.Error.Should().Be(FailingCommandHandler.Rejection);
        host.Log.Calls.Should().Equal("Begin", "handler", "Rollback");
    }

    [Fact]
    public async Task CommandWhoseHandlerThrows_RollsBackAndPropagatesTheException()
    {
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch(new ExplodingCommand());

        await act.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("boom");
        host.Log.Calls.Should().Equal("Begin", "Rollback");
    }

    [Fact]
    public async Task BehaviorThatShortCircuits_StopsTheChainAndTheTransactionRollsBack()
    {
        using var host = new TestHost(services =>
        {
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(FirstBehavior<,>));
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ShortCircuitBehavior<,>));
            services.AddScoped(typeof(IPipelineBehavior<,>), typeof(SecondBehavior<,>));
        });

        var result = await host.Commands.Dispatch(new ProbeCommand());

        result.Error.Should().Be(ShortCircuitBehavior<ProbeCommand, Result>.Stopped);
        host.Log.Calls.Should().Equal("Begin", "first:before", "first:after", "Rollback");
    }

    [Fact]
    public async Task CommandWithoutAHandler_FailsBeforeAnyBehaviorRuns()
    {
        // Falta de handler é erro de configuração: nem a transação chega a ser aberta.
        using var host = new TestHost();

        var act = () => host.Commands.Dispatch(new UnhandledCommand());

        await act.Should().ThrowExactlyAsync<InvalidOperationException>();
        host.Log.Calls.Should().BeEmpty();
        host.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Dispatch_PassesTheCancellationTokenThroughTheWholeChain()
    {
        using var host = new TestHost();
        using var source = new CancellationTokenSource();

        await host.Commands.Dispatch(new ProbeCommand(), source.Token);

        host.Log.Tokens.Should().ContainKey("Begin").WhoseValue.Should().Be(source.Token);
        host.Log.Tokens.Should().ContainKey("handler").WhoseValue.Should().Be(source.Token);
        host.Log.Tokens.Should().ContainKey("Commit").WhoseValue.Should().Be(source.Token);
    }

    [Fact]
    public async Task Dispatch_IsLoggedOnceWithTheOutcomeOfTheWholeChain()
    {
        using var host = new TestHost();

        await host.Commands.Dispatch(new RegisterPerson("", ""));

        var entry = host.Sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Information);
        entry.Properties["Request"].Should().Be("RegisterPerson");
        entry.Properties["Outcome"].Should().Be("failure");
        entry.Properties["ErrorCode"].Should().Be("validation.failed");
    }

    [Fact]
    public async Task Dispatch_LogsTheExceptionsOfTheInnerBehaviors()
    {
        // O log é o comportamento mais externo: vê até a falha da transação.
        using var host = new TestHost(services => services.AddScoped<IAtomicWork>(
            provider => new RecordingAtomicWork(provider.GetRequiredService<CallLog>()) { FailOn = "Begin" }));

        var act = () => host.Commands.Dispatch(new ProbeCommand());

        await act.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("Begin failed.");
        var entry = host.Sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["Outcome"].Should().Be("exception");
        host.Log.Calls.Should().Equal("Begin");
    }

    private static void AddOrderedBehaviors(IServiceCollection services)
    {
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(FirstBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(SecondBehavior<,>));
    }
}
