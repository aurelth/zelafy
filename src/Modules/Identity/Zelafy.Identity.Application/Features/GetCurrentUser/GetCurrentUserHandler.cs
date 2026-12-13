using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.GetCurrentUser;

internal sealed class GetCurrentUserHandler(IUserRepository users) : IQueryHandler<GetCurrentUserQuery, CurrentUser>
{
    public async Task<Result<CurrentUser>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        var user = await users.Find(query.UserId, cancellationToken);

        // Um token válido de um usuário que não existe mais: a sessão não vale, e a resposta é a mesma de um token ruim.
        return user is null
            ? Result.Failure<CurrentUser>(IdentityErrors.SessionInvalid)
            : new CurrentUser(user.Id, user.Phone.Masked, user.CreatedAt);
    }
}
