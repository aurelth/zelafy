using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.Offers;
using Zelafy.Marketplace.Application.Features.OpenOrders;
using Zelafy.Marketplace.Application.Features.SubmitProposal;
using Zelafy.Marketplace.Application.Features.WithdrawProposal;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// As propostas dos dois lados: em <c>/professional</c>, os pedidos que o profissional verificado pode orçar e as propostas
/// dele; em <c>/orders/{id}/proposals</c>, o que o cliente compara e o perfil de quem propôs. O que não é da pessoa responde
/// como se não existisse.
/// </summary>
internal sealed class ProposalEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply).RequireAuthorization();

        var professional = marketplace.MapGroup("/professional");
        professional.MapGet("/orders", (ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => Read(user, queries, id => new ListOpenOrdersQuery(id), cancellationToken));
        professional.MapGet("/orders/{id:guid}", (Guid id, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => Read(user, queries, me => new GetOpenOrderQuery(me, id), cancellationToken));
        professional.MapGet("/orders/{id:guid}/photos/{position:int}", OpenOrderPhoto);
        professional.MapPost("/orders/{id:guid}/proposals", Submit).RequireRateLimiting(RateLimitPolicies.OrderSubmit);
        professional.MapGet("/proposals", (ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => Read(user, queries, id => new ListSentProposalsQuery(id), cancellationToken));
        professional.MapPost("/proposals/{id:guid}/withdrawal", Withdraw);

        var offers = marketplace.MapGroup("/orders/{orderId:guid}/proposals");
        offers.MapGet("", (Guid orderId, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => Read(user, queries, id => new ListOffersQuery(id, orderId), cancellationToken));
        offers.MapGet("/{id:guid}", (Guid orderId, Guid id, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
            => Read(user, queries, me => new GetOfferQuery(me, orderId, id), cancellationToken));
        offers.MapGet("/{id:guid}/photo", OpenProfessionalPhoto);
    }

    private static async Task<IResult> Read<TResponse>(
        ClaimsPrincipal user,
        IQueryDispatcher queries,
        Func<Guid, IQuery<TResponse>> query,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(query(userId), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Submit(
        Guid id,
        ProposalInput body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new SubmitProposalCommand(userId, id, body), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Withdraw(Guid id, ClaimsPrincipal user, ICommandDispatcher commands, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new WithdrawProposalCommand(userId, id), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> OpenOrderPhoto(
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

        var result = await queries.Dispatch(new GetOpenOrderPhotoQuery(userId, id, position), cancellationToken);
        return result.ToPhoto(http);
    }

    /// <summary>A foto de perfil de quem propôs. A rota diz a proposta, nunca a pessoa.</summary>
    private static async Task<IResult> OpenProfessionalPhoto(
        Guid orderId,
        Guid id,
        ClaimsPrincipal user,
        HttpContext http,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var professional = await queries.Dispatch(new FindOfferProfessionalQuery(userId, orderId, id), cancellationToken);
        return professional.IsSuccess ? await Photos.Open(professional.Value, http, queries, cancellationToken) : professional.ToHttpResult();
    }
}
