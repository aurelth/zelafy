using Zelafy.Api.Endpoints;
using Zelafy.Api.Http;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.IntegrationTests;

/// <summary>Endpoints que só existem nos testes, para provocar cada comportamento da API.</summary>
internal sealed class TestEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/test/throw", Throw);
        endpoints.MapGet("/test/bad-request", BadRequest);
        endpoints.MapGet("/test/orders/{id}", (string id) => Results.Ok(id));
        endpoints.MapGet("/test/professional-only", () => Results.Ok("professional"))
            .RequireAuthorization(policy => policy.RequireRole(UserRoles.ProfessionalCode));
        endpoints.MapGet("/test/client-only", () => Results.Ok("client"))
            .RequireAuthorization(policy => policy.RequireRole(UserRoles.ClientCode));
        endpoints.MapPost("/test/body", (BodyPayload body) => Results.Ok(body.Name));

        endpoints.MapGet(
            "/test/result/{kind}",
            async (string kind, ICommandDispatcher dispatcher, CancellationToken cancellationToken) =>
                kind == "value"
                    ? (await dispatcher.Dispatch(new ProbeValueCommand(), cancellationToken)).ToHttpResult()
                    : (await dispatcher.Dispatch(new ProbeCommand(kind), cancellationToken)).ToHttpResult());

        endpoints.MapGet(
            "/test/slow",
            async (SlowSignal signal, CancellationToken cancellationToken) =>
            {
                signal.Started.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return Results.Ok();
            });
    }

    private static IResult Throw() => throw new InvalidOperationException("boom-marker");

    private static IResult BadRequest() => throw new BadHttpRequestException("bad-marker", StatusCodes.Status400BadRequest);

    private sealed record BodyPayload(string Name);
}

/// <summary>Avisa o teste de que a requisição lenta já chegou ao servidor, para ele poder cancelá-la.</summary>
internal sealed class SlowSignal
{
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

internal sealed record ProbeCommand(string Kind) : ICommand;

internal sealed record ProbeValueCommand : ICommand<int>;

internal sealed class ProbeCommandHandler : ICommandHandler<ProbeCommand>
{
    public Task<Result> Handle(ProbeCommand command, CancellationToken cancellationToken)
        => Task.FromResult(command.Kind switch
        {
            "ok" => Result.Success(),
            "validation" => Result.Failure(Error.Validation("test.validation", "Dados inválidos.")),
            "validation-details" => Result.Failure(Error.Validation(
                "test.validation",
                "Dados inválidos.",
                [
                    new ErrorDetail("email", "email.required", "Informe o e-mail."),
                    new ErrorDetail("email", "email.invalid", "O e-mail é inválido."),
                    new ErrorDetail(string.Empty, "request.incomplete", "O pedido está incompleto."),
                ])),
            "notfound" => Result.Failure(Error.NotFound("test.not_found", "Não encontrado.")),
            "conflict" => Result.Failure(Error.Conflict("test.conflict", "Em conflito.")),
            "unauthorized" => Result.Failure(Error.Unauthorized("test.unauthorized", "Não autenticado.")),
            "forbidden" => Result.Failure(Error.Forbidden("test.forbidden", "Sem permissão.")),
            _ => Result.Failure(Error.Failure("test.failure", "Falha interna com detalhe secreto.")),
        });
}

internal sealed class ProbeValueCommandHandler : ICommandHandler<ProbeValueCommand, int>
{
    public Task<Result<int>> Handle(ProbeValueCommand command, CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(42));
}

/// <summary>Transação que não faz nada: os testes da API não falam com o banco (os da persistência falam).</summary>
internal sealed class NoOpAtomicWork : IAtomicWork
{
    public Task Begin(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task Commit(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task Rollback(CancellationToken cancellationToken) => Task.CompletedTask;
}
