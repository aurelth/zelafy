using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Marketplace.Application.Features.FindAddress;
using Zelafy.Marketplace.Application.Features.WaitingList;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

/// <summary>
/// "Onde vai ser?": o endereço de um CEP, aberto a todos e com limite por endereço de rede, e a lista de espera das cidades
/// que o Zelafy ainda não atende, que é da própria pessoa e exige login.
/// </summary>
internal sealed class AddressEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var marketplace = endpoints.MapGroup("/api/marketplace").AddEndpointFilter(NoStoreFilter.Apply);

        // É POST, e não GET com o CEP no caminho, para o CEP não ir parar no log de pedidos da API e do nginx.
        marketplace.MapPost("/postal-code", FindAddress).RequireRateLimiting(RateLimitPolicies.PostalCode);
        marketplace.MapGet("/waiting-list/{ibgeCode:int}", GetWaitingList).RequireAuthorization();
        marketplace.MapPut("/waiting-list/{ibgeCode:int}", JoinWaitingList).RequireAuthorization();
    }

    private static async Task<IResult> FindAddress(PostalCodeBody body, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        var result = await queries.Dispatch(new FindAddressQuery(body.PostalCode), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GetWaitingList(int ibgeCode, ClaimsPrincipal user, IQueryDispatcher queries, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new GetWaitingListQuery(userId, ibgeCode), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> JoinWaitingList(int ibgeCode, ClaimsPrincipal user, ICommandDispatcher commands, CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new JoinWaitingListCommand(userId, ibgeCode), cancellationToken);
        return result.ToHttpResult();
    }

    private sealed record PostalCodeBody(string? PostalCode);
}
