using System.Security.Claims;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Http;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Marketplace;

internal static class OwnReads
{
    /// <summary>Uma consulta sobre o que é da própria pessoa: o id dela vem sempre do token, nunca do endereço.</summary>
    public static async Task<IResult> Read<TResponse>(
        this ClaimsPrincipal user,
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
}
