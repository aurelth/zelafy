using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.ApproveVerification;
using Zelafy.Marketplace.Application.Features.GetVerificationCase;
using Zelafy.Marketplace.Application.Features.GetVerificationDocument;
using Zelafy.Marketplace.Application.Features.ListVerificationQueue;
using Zelafy.Marketplace.Application.Features.RequestVerificationAdjustment;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Admin;

/// <summary>
/// A verificação de profissionais no painel do Admin: a fila por estado, o cadastro com os documentos, a foto de cada
/// documento e as duas decisões (aprovar e pedir ajuste). Endpoints finos: a regra está no módulo Marketplace. O grupo
/// herda de <see cref="AdminGroups"/> o papel de Admin e o "sem cache".
/// </summary>
internal sealed class AdminVerificationEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var verifications = AdminGroups.Create(endpoints, "/verifications");

        verifications.MapGet("/", List);
        verifications.MapGet("/{userId:guid}", Get);
        verifications.MapGet("/{userId:guid}/documents/{type}", OpenDocument);
        verifications.MapPost("/{userId:guid}/approval", Approve);
        verifications.MapPost("/{userId:guid}/adjustment", RequestAdjustment);
    }

    private static async Task<IResult> List(string? status, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new ListVerificationQueueQuery(status), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Get(Guid userId, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetVerificationCaseQuery(userId), cancellationToken);
        return result.ToHttpResult();
    }

    // A foto sai pela API, e nunca por um endereço público: só quem é Admin a abre, e nada dela fica em cache. O tipo
    // do arquivo veio da conferência do envio (JPG ou PNG); o "nosniff" impede o navegador de adivinhar outro.
    private static async Task<IResult> OpenDocument(
        Guid userId,
        string type,
        HttpContext http,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new GetVerificationDocumentQuery(userId, type), cancellationToken);

        return result.ToHttpResult(content =>
        {
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Stream(content.Content, content.ContentType);
        });
    }

    private static async Task<IResult> Approve(
        Guid userId,
        ClaimsPrincipal admin,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!admin.TryGetUserId(out var reviewerId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new ApproveVerificationCommand(reviewerId, userId), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> RequestAdjustment(
        Guid userId,
        AdjustmentBody body,
        ClaimsPrincipal admin,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!admin.TryGetUserId(out var reviewerId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new RequestVerificationAdjustmentCommand(reviewerId, userId, body.Note), cancellationToken);
        return result.ToHttpResult();
    }

    internal sealed record AdjustmentBody(string? Note);
}
