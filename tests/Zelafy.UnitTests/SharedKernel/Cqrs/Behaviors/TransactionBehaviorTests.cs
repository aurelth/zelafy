using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Cqrs.Behaviors;
using Zelafy.SharedKernel.Results;
using static Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors.BehaviorHelpers;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

public class TransactionBehaviorTests
{
    private readonly CallLog _log = new();

    [Fact]
    public async Task Handle_OnSuccess_BeginsRunsTheHandlerAndCommits()
    {
        var expected = Result.Success();

        var result = await Create().Handle(new ProbeCommand(), Next(_log, expected), CancellationToken.None);

        result.Should().BeSameAs(expected);
        _log.Calls.Should().Equal("Begin", "next", "Commit");
    }

    [Fact]
    public async Task Handle_WithAResponse_CommitsAndReturnsTheValue()
    {
        var behavior = new TransactionBehavior<RegisterPerson, Result<Guid>>(new RecordingAtomicWork(_log));
        var expected = Result.Success(Guid.NewGuid());

        var result = await behavior.Handle(new RegisterPerson("a", "b"), Next(_log, expected), CancellationToken.None);

        result.Should().BeSameAs(expected);
        _log.Calls.Should().Equal("Begin", "next", "Commit");
    }

    [Fact]
    public async Task Handle_OnAFailedResult_RollsBackAndReturnsTheFailure()
    {
        var failure = Result.Failure(ErrorOf(ErrorType.Conflict));

        var result = await Create().Handle(new ProbeCommand(), Next(_log, failure), CancellationToken.None);

        result.Should().BeSameAs(failure);
        _log.Calls.Should().Equal("Begin", "next", "Rollback");
    }

    [Fact]
    public async Task Handle_WhenTheHandlerThrows_RollsBackAndRethrowsTheSameException()
    {
        var boom = new InvalidOperationException("boom");

        var act = () => Create().Handle(new ProbeCommand(), Throwing<Result>(_log, boom), CancellationToken.None);

        (await act.Should().ThrowExactlyAsync<InvalidOperationException>()).Which.Should().BeSameAs(boom);
        _log.Calls.Should().Equal("Begin", "next", "Rollback");
    }

    [Fact]
    public async Task Handle_WhenCommitThrows_RollsBackAndRethrowsTheCommitException()
    {
        var act = () => Create(failOn: "Commit")
            .Handle(new ProbeCommand(), Next(_log, Result.Success()), CancellationToken.None);

        (await act.Should().ThrowExactlyAsync<InvalidOperationException>()).WithMessage("Commit failed.");
        _log.Calls.Should().Equal("Begin", "next", "Commit", "Rollback");
    }

    [Fact]
    public async Task Handle_WhenBeginThrows_NeitherRunsTheHandlerNorRollsBack()
    {
        var act = () => Create(failOn: "Begin")
            .Handle(new ProbeCommand(), Next(_log, Result.Success()), CancellationToken.None);

        (await act.Should().ThrowExactlyAsync<InvalidOperationException>()).WithMessage("Begin failed.");
        _log.Calls.Should().Equal("Begin");
    }

    [Fact]
    public async Task Handle_PassesTheRequestTokenToBeginAndCommit()
    {
        using var source = new CancellationTokenSource();

        await Create().Handle(new ProbeCommand(), Next(_log, Result.Success()), source.Token);

        _log.Tokens["Begin"].Should().Be(source.Token);
        _log.Tokens["Commit"].Should().Be(source.Token);
    }

    [Fact]
    public async Task Handle_RollsBackEvenWhenTheRequestWasCanceled()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var canceled = new OperationCanceledException(source.Token);

        var act = () => Create().Handle(new ProbeCommand(), Throwing<Result>(_log, canceled), source.Token);

        await act.Should().ThrowExactlyAsync<OperationCanceledException>();
        _log.Calls.Should().Equal("Begin", "next", "Rollback");
        _log.Tokens["Rollback"].IsCancellationRequested.Should().BeFalse("o desfazer não pode ser abortado pelo cancelamento");
    }

    [Fact]
    public void Constructor_WithoutAtomicWork_Throws()
    {
        var act = () => new TransactionBehavior<ProbeCommand, Result>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    private TransactionBehavior<ProbeCommand, Result> Create(string? failOn = null)
        => new(new RecordingAtomicWork(_log) { FailOn = failOn });
}
