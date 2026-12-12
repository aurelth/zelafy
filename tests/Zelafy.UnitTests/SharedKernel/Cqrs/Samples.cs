using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

// Comandos e consultas de exemplo, genéricos de propósito: servem só para exercitar os despachantes.

internal sealed class Recorder
{
    public CancellationToken LastToken { get; set; }

    public string? RenamedTo { get; set; }
}

internal sealed class ScopeMarker
{
    public Guid Id { get; } = Guid.NewGuid();
}

internal sealed record CreateThing(Guid Id) : ICommand<Guid>;

internal sealed record RenameThing(string Name) : ICommand;

internal sealed record RejectedCommand : ICommand<int>;

internal sealed record ExplodingCommand : ICommand<int>;

internal sealed record UnhandledCommand : ICommand<int>;

internal sealed record GetThingName(Guid Id) : IQuery<string>;

internal sealed record GetScopeId : IQuery<Guid>;

internal sealed record RejectedQuery : IQuery<int>;

internal sealed record ExplodingQuery : IQuery<int>;

internal sealed record UnhandledQuery : IQuery<int>;

internal sealed class CreateThingHandler(Recorder recorder) : ICommandHandler<CreateThing, Guid>
{
    public Task<Result<Guid>> Handle(CreateThing command, CancellationToken cancellationToken)
    {
        recorder.LastToken = cancellationToken;
        return Task.FromResult(Result.Success(command.Id));
    }
}

internal sealed class RenameThingHandler(Recorder recorder) : ICommandHandler<RenameThing>
{
    public Task<Result> Handle(RenameThing command, CancellationToken cancellationToken)
    {
        recorder.RenamedTo = command.Name;
        return Task.FromResult(Result.Success());
    }
}

internal sealed class RejectedCommandHandler : ICommandHandler<RejectedCommand, int>
{
    public static readonly Error Rejection = Error.Conflict("thing.rejected", "The thing was rejected.");

    public Task<Result<int>> Handle(RejectedCommand command, CancellationToken cancellationToken)
        => Task.FromResult(Result.Failure<int>(Rejection));
}

internal sealed class ExplodingCommandHandler : ICommandHandler<ExplodingCommand, int>
{
    public Task<Result<int>> Handle(ExplodingCommand command, CancellationToken cancellationToken)
        => throw new InvalidOperationException("boom");
}

internal sealed class GetThingNameHandler(Recorder recorder) : IQueryHandler<GetThingName, string>
{
    public Task<Result<string>> Handle(GetThingName query, CancellationToken cancellationToken)
    {
        recorder.LastToken = cancellationToken;
        return Task.FromResult(Result.Success($"thing-{query.Id}"));
    }
}

internal sealed class GetScopeIdHandler(ScopeMarker marker) : IQueryHandler<GetScopeId, Guid>
{
    public Task<Result<Guid>> Handle(GetScopeId query, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(marker.Id));
}

internal sealed class RejectedQueryHandler : IQueryHandler<RejectedQuery, int>
{
    public static readonly Error Rejection = Error.NotFound("thing.not_found", "The thing was not found.");

    public Task<Result<int>> Handle(RejectedQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Result.Failure<int>(Rejection));
}

internal sealed class ExplodingQueryHandler : IQueryHandler<ExplodingQuery, int>
{
    public Task<Result<int>> Handle(ExplodingQuery query, CancellationToken cancellationToken)
        => throw new InvalidOperationException("boom");
}

// Casos que o registro precisa tratar: um segundo handler para o mesmo comando,
// um handler abstrato e um handler genérico aberto.

internal sealed class DuplicateCreateThingHandler : ICommandHandler<CreateThing, Guid>
{
    public Task<Result<Guid>> Handle(CreateThing command, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(command.Id));
}

internal abstract class AbstractCreateThingHandler : ICommandHandler<CreateThing, Guid>
{
    public abstract Task<Result<Guid>> Handle(CreateThing command, CancellationToken cancellationToken);
}

internal sealed class OpenGenericCreateThingHandler<T> : ICommandHandler<CreateThing, Guid>
{
    public Task<Result<Guid>> Handle(CreateThing command, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(command.Id));
}

// Um handler que trata mais de um pedido, e um comando que aceita mais de um tipo de resposta.

internal sealed record PingCommand : ICommand;

internal sealed record PongQuery : IQuery<string>;

internal sealed class PingPongHandler : ICommandHandler<PingCommand>, IQueryHandler<PongQuery, string>
{
    public Task<Result> Handle(PingCommand command, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success());

    public Task<Result<string>> Handle(PongQuery query, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success("pong"));
}

internal sealed record DualResponseCommand : ICommand<int>, ICommand<string>;

internal sealed class DualResponseCommandHandler :
    ICommandHandler<DualResponseCommand, int>,
    ICommandHandler<DualResponseCommand, string>
{
    // Os dois métodos só diferem no tipo de retorno, por isso são implementações explícitas.
    Task<Result<int>> ICommandHandler<DualResponseCommand, int>.Handle(
        DualResponseCommand command,
        CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(7));

    Task<Result<string>> ICommandHandler<DualResponseCommand, string>.Handle(
        DualResponseCommand command,
        CancellationToken cancellationToken)
        => Task.FromResult(Result.Success("seven"));
}

internal static class SampleHandlers
{
    public static readonly Type[] All =
    [
        typeof(CreateThingHandler),
        typeof(RenameThingHandler),
        typeof(RejectedCommandHandler),
        typeof(ExplodingCommandHandler),
        typeof(GetThingNameHandler),
        typeof(GetScopeIdHandler),
        typeof(RejectedQueryHandler),
        typeof(ExplodingQueryHandler),
        typeof(PingPongHandler),
        typeof(DualResponseCommandHandler),
    ];
}
