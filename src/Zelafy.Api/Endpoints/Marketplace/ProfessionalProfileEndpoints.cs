using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;
using Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;
using Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;
using Zelafy.Marketplace.Application.Features.SubmitVerification;
using Zelafy.Marketplace.Application.Features.UploadVerificationDocument;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// O perfil de profissional da própria pessoa (passo 1 do "Atender pelo Zelafy") e a verificação dos documentos dela
/// (passo 2). Endpoints finos: a regra está no módulo Marketplace.
/// </summary>
internal sealed class ProfessionalProfileEndpoints : IEndpointModule
{
    // A cerca de fora do envio: os 10 MB da foto mais a folga do próprio corpo multipart. A regra exata de 10 MB (e de
    // JPG ou PNG) é do módulo, que confere o arquivo; isto só impede o servidor de ler um corpo enorme.
    internal const long DocumentRequestLimitBytes = (10L * 1024 * 1024) + (256 * 1024);

    public void Map(IEndpointRouteBuilder endpoints)
    {
        // São dados da própria pessoa: nada vai para cache de navegador nem de proxy. A exigência do token é de cada
        // rota, não do grupo: o que o Marketplace abrir ao público depois (a busca) vive no mesmo prefixo.
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply);

        marketplace.MapGet("/professional-profile", Get).RequireAuthorization();
        marketplace.MapPut("/professional-profile", Save).RequireAuthorization();

        // O envio da foto é multipart. A API só usa o token no cabeçalho (nunca cookie para estas rotas), então não há
        // o que o antiforgery proteja; sem o DisableAntiforgery o ASP.NET exigiria o middleware dele.
        marketplace.MapPut("/professional-profile/documents/{type}", UploadDocument)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.DocumentUpload)
            .LimitRequestBody(DocumentRequestLimitBytes)
            .DisableAntiforgery();
        marketplace.MapDelete("/professional-profile/documents/{type}", RemoveDocument).RequireAuthorization();
        marketplace.MapPost("/professional-profile/verification", SubmitVerification).RequireAuthorization();
    }

    private static async Task<IResult> Get(
        ClaimsPrincipal user,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new GetProfessionalProfileQuery(userId), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> Save(
        ProfessionalProfileBody body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var command = new SaveProfessionalProfileCommand(userId, body.Services ?? [], body.Cities ?? [], body.About ?? string.Empty);
        var result = await commands.Dispatch(command, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> UploadDocument(
        string type,
        IFormFile? file,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<ProfessionalProfileEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        // Sem o campo "file" a resposta é a mesma de um arquivo que não é foto: quem decide é o módulo.
        await using var content = file?.OpenReadStream() ?? Stream.Null;
        var result = await commands.Dispatch(new UploadVerificationDocumentCommand(userId, type, file?.FileName, content), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedDocumentsCommand(), logger);
        return result.ToHttpResult();
    }

    private static async Task<IResult> RemoveDocument(
        string type,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        ILogger<ProfessionalProfileEndpoints> logger,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new RemoveVerificationDocumentCommand(userId, type), cancellationToken);

        await commands.PurgeAfter(result, new PurgeDiscardedDocumentsCommand(), logger);
        return result.ToHttpResult();
    }

    private static async Task<IResult> SubmitVerification(
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new SubmitVerificationCommand(userId), cancellationToken);
        return result.ToHttpResult();
    }

    internal sealed record ProfessionalProfileBody(string?[]? Services, string?[]? Cities, string? About);
}
