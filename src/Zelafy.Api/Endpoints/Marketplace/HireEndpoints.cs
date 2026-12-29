using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.CancelHire;
using Zelafy.Marketplace.Application.Features.Checkout;
using Zelafy.Marketplace.Application.Features.HireProfessional;
using Zelafy.Marketplace.Application.Features.Jobs;
using Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;
using Zelafy.Marketplace.Application.Features.SimulatePayment;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// A contratação dos dois lados: em <c>/orders/{id}</c>, o cliente confere, paga e desfaz; em <c>/professional/jobs</c>, os
/// serviços para que o profissional foi contratado. O que não é da pessoa responde como se não existisse.
/// </summary>
internal sealed class HireEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply).RequireAuthorization();

        var order = marketplace.MapGroup("/orders/{orderId:guid}");
        order.MapGet("/proposals/{id:guid}/checkout", (Guid orderId, Guid id, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => user.Read(queries, me => new GetCheckoutQuery(me, orderId, id), cancellationToken));
        order.MapPost("/hires", Hire).RequireRateLimiting(RateLimitPolicies.OrderSubmit);
        order.MapPost("/hire/cancellation", Cancel);
        order.MapPost("/hire/simulation", Simulate);

        var jobs = marketplace.MapGroup("/professional/jobs");
        jobs.MapGet("", (ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => user.Read(queries, me => new ListJobsQuery(me), cancellationToken));
        jobs.MapGet("/{id:guid}", (Guid id, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => user.Read(queries, me => new GetJobQuery(me, id), cancellationToken));
        jobs.MapGet("/{id:guid}/photos/{position:int}", OpenPhoto);
        jobs.MapPost("/{id:guid}/cancellation", Leave);
    }

    /// <summary>
    /// Dois comandos, cada um na sua transação: a contratação é gravada antes da cobrança, para nenhum pagamento ficar sem
    /// dono (ver <see cref="StartHireCommand"/>).
    /// </summary>
    private static async Task<IResult> Hire(
        Guid orderId,
        HireInput body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var started = await commands.Dispatch(new StartHireCommand(userId, orderId, body), cancellationToken);
        if (started.IsFailure)
        {
            return started.ToHttpResult();
        }

        var charged = await commands.Dispatch(new ChargeHireCommand(userId, orderId, started.Value, body), cancellationToken);
        return charged.ToHttpResult();
    }

    private static async Task<IResult> Cancel(
        Guid orderId,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<HireEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new CancelHireCommand(userId, orderId), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedDocumentsCommand(), logger);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Simulate(
        Guid orderId,
        SimulationBody body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new SimulatePaymentCommand(userId, orderId, body.Paid), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Leave(Guid id, ClaimsPrincipal user, ICommandDispatcher commands, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new LeaveJobCommand(userId, id), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> OpenPhoto(
        Guid id,
        int position,
        ClaimsPrincipal user,
        HttpContext http,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new GetJobPhotoQuery(userId, id, position), cancellationToken);
        return result.ToPhoto(http);
    }

    /// <summary>O que quem testa decide sobre um Pix de mentira: pago, ou com o prazo vencido.</summary>
    internal sealed record SimulationBody(bool Paid);
}
