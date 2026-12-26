using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.DirectLogin;

internal sealed class DirectLoginHandler(
    ILoginChallengeRepository challenges,
    IUserRepository users,
    LoginSessions sessions,
    IOptions<DirectLoginOptions> options,
    TimeProvider time)
    : ICommandHandler<DirectLoginCommand, DirectLoginResult>
{
    public async Task<Result<DirectLoginResult>> Handle(DirectLoginCommand command, CancellationToken cancellationToken)
    {
        // A API nem publica a rota quando a opção está desligada; aqui é a segunda barreira, para quem chamar o comando.
        if (!options.Value.Enabled)
        {
            return Result.Failure<DirectLoginResult>(IdentityErrors.DirectLoginUnavailable);
        }

        var parsed = PhoneNumber.Create(command.Phone);
        if (parsed.IsFailure)
        {
            return Result.Failure<DirectLoginResult>(parsed.Error);
        }

        var phone = parsed.Value;

        // Só pela trava do celular, que vale até o fim da transação: dois primeiros logins simultâneos do mesmo número
        // passam um de cada vez, e o segundo já encontra a conta criada.
        _ = await challenges.FindLatest(phone, cancellationToken);

        var user = await users.FindByPhone(phone, cancellationToken);

        // O Admin vê os documentos de todo mundo: saber o celular dele não pode bastar para entrar.
        if (user is not null && user.Roles.Contains(UserRole.Admin))
        {
            return new DirectLoginResult(DirectLoginStatus.CodeRequired, null);
        }

        var session = await sessions.Open(phone, user, time.GetUtcNow(), cancellationToken);
        return new DirectLoginResult(DirectLoginStatus.Accepted, session);
    }
}
