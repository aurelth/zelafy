using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Application;

/// <summary>O fim de todo login: registra a pessoa (criando a conta no primeiro) e abre uma sessão nova.</summary>
internal sealed class LoginSessions(IUserRepository users, SessionIssuer sessionIssuer)
{
    /// <param name="phone">O celular de quem entra.</param>
    /// <param name="existing">A conta do celular, ou nula se ele ainda não tem uma.</param>
    /// <param name="now">O instante do login.</param>
    /// <param name="cancellationToken">Cancela o pedido.</param>
    public async Task<Session> Open(PhoneNumber phone, User? existing, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var user = existing;
        if (user is null)
        {
            user = User.Register(Guid.CreateVersion7(now), phone, now);
            await users.Add(user, cancellationToken);
        }
        else
        {
            user.RecordLogin(now);
            await users.Update(user, cancellationToken);
        }

        var tokens = await sessionIssuer.Start(user, Guid.CreateVersion7(now), now, cancellationToken);
        return new Session(user.Id, existing is null, user.IsProfileComplete, tokens);
    }
}
