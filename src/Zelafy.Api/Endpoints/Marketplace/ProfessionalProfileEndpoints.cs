using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>O perfil de profissional da própria pessoa (passo 1 do "Atender pelo Zelafy"). Endpoints finos: a regra está no módulo Marketplace.</summary>
internal sealed class ProfessionalProfileEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        // São dados da própria pessoa: nada vai para cache de navegador nem de proxy. A exigência do token é de cada
        // rota, não do grupo: o que o Marketplace abrir ao público depois (a busca) vive no mesmo prefixo.
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply);

        marketplace.MapGet("/professional-profile", Get).RequireAuthorization();
        marketplace.MapPut("/professional-profile", Save).RequireAuthorization();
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

    internal sealed record ProfessionalProfileBody(string?[]? Services, string?[]? Cities, string? About);
}
