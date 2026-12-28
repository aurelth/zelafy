using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.CancelOrder;
using Zelafy.Marketplace.Application.Features.GetServiceQuestions;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;
using Zelafy.Marketplace.Application.Features.SubmitOrder;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// O pedido do cliente: as perguntas do serviço (abertas a todos), o envio com as fotos e os pedidos da própria pessoa. O
/// pedido de outra pessoa responde como se não existisse.
/// </summary>
internal sealed class OrderEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply);

        marketplace.MapGet("/questions", GetQuestions);

        // Multipart com o token no cabeçalho: como no envio de documentos, não há o que o antiforgery proteja.
        marketplace.MapPost("/orders", Submit)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.OrderSubmit)
            .LimitRequestBody(SubmitOrderCommand.MaxRequestBytes)
            .DisableAntiforgery();
        marketplace.MapGet("/orders", List).RequireAuthorization();
        marketplace.MapGet("/orders/{id:guid}", Get).RequireAuthorization();
        marketplace.MapPost("/orders/{id:guid}/cancellation", Cancel).RequireAuthorization();
        marketplace.MapGet("/orders/{id:guid}/photos/{position:int}", OpenPhoto).RequireAuthorization();
    }

    private static async Task<IResult> GetQuestions(string? service, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetServiceQuestionsQuery(service), cancellationToken);
        return result.ToHttpResult();
    }

    /// <summary>O pedido vem no campo "order", em JSON, e as fotos no campo "photos", na ordem.</summary>
    private static async Task<IResult> Submit(
        HttpRequest request,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var form = request.HasFormContentType ? await request.ReadFormAsync(cancellationToken) : FormCollection.Empty;
        var order = ReadOrder(form["order"], json.Value.SerializerOptions);
        var photos = form.Files.GetFiles("photos").Select(file => file.OpenReadStream()).ToList();
        try
        {
            var result = await commands.Dispatch(new SubmitOrderCommand(userId, order, photos), cancellationToken);
            return result.ToHttpResult();
        }
        finally
        {
            foreach (var photo in photos)
            {
                await photo.DisposeAsync();
            }
        }
    }

    private static async Task<IResult> List(ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new ListOrdersQuery(userId), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Get(Guid id, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new GetOrderQuery(userId, id), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Cancel(
        Guid id,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<OrderEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new CancelOrderCommand(userId, id), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedDocumentsCommand(), logger);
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

        var result = await queries.Dispatch(new GetOrderPhotoQuery(userId, id, position), cancellationToken);
        return result.ToHttpResult(photo =>
        {
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(photo.Content, photo.ContentType);
        });
    }

    private static OrderInput? ReadOrder(string? json, JsonSerializerOptions options)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<OrderInput>(json, options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
