using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.RequestLoginCode;

internal sealed class RequestLoginCodeHandler(
    ILoginChallengeRepository challenges,
    IOtpCodes codes,
    IOtpSender sender,
    IOptions<OtpOptions> options,
    TimeProvider time)
    : ICommandHandler<RequestLoginCodeCommand, LoginCodeRequest>
{
    private static readonly TimeSpan RequestWindow = TimeSpan.FromHours(1);

    public async Task<Result<LoginCodeRequest>> Handle(RequestLoginCodeCommand command, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Create(command.Phone);
        if (parsed.IsFailure)
        {
            return Result.Failure<LoginCodeRequest>(parsed.Error);
        }

        var phone = parsed.Value;
        var policy = options.Value;
        var now = time.GetUtcNow();

        var screening = await Screen(phone, policy, now, cancellationToken);
        if (screening.Refusal is not null)
        {
            return screening.Refusal;
        }

        var code = codes.Generate();
        var challenge = LoginChallenge.Issue(Guid.CreateVersion7(now), phone, codes.Hash(phone, code), now, policy.CodeLifetime);
        await challenges.Add(challenge, cancellationToken);

        // Se o envio falhar, o comando falha e o pipeline desfaz o desafio: ninguém fica com um código que não chegou.
        var sent = await sender.Send(phone, code, cancellationToken);
        if (sent.IsFailure)
        {
            return Result.Failure<LoginCodeRequest>(sent.Error);
        }

        // Este pedido também conta na hora: o que sobra é o limite menos os da janela e menos este (nunca negativo:
        // com o limite já atingido o pedido foi recusado antes).
        var requestsLeft = policy.MaxRequestsPerHour - screening.RequestsInWindow - 1;
        return new LoginCodeRequest(
            LoginCodeRequestStatus.Sent,
            RetryAfter.Seconds(policy.ResendInterval),
            phone.Masked,
            requestsLeft);
    }

    /// <summary>Quem recusa o pedido (se alguém) e quantos pedidos o celular já fez na última hora.</summary>
    private sealed record Screening(LoginCodeRequest? Refusal, int RequestsInWindow);

    private async Task<Screening> Screen(
        PhoneNumber phone,
        OtpOptions policy,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var latest = await challenges.FindLatest(phone, cancellationToken);

        if (latest is { LockedUntil: { } lockedUntil } && latest.IsLocked(now))
        {
            return Refused(LoginCodeRequestStatus.Locked, lockedUntil - now, phone);
        }

        if (latest is not null && latest.CreatedAt + policy.ResendInterval > now)
        {
            return Refused(LoginCodeRequestStatus.WaitToResend, latest.CreatedAt + policy.ResendInterval - now, phone);
        }

        var recent = await challenges.CreatedSince(phone, now - RequestWindow, cancellationToken);
        if (recent.Count >= policy.MaxRequestsPerHour)
        {
            // Libera quando o pedido mais antigo que ainda conta sair da janela de uma hora.
            var oldestThatCounts = recent[recent.Count - policy.MaxRequestsPerHour];
            return Refused(LoginCodeRequestStatus.TooManyRequests, oldestThatCounts + RequestWindow - now, phone);
        }

        return new Screening(null, recent.Count);
    }

    private static Screening Refused(LoginCodeRequestStatus status, TimeSpan wait, PhoneNumber phone)
        => new(new LoginCodeRequest(status, RetryAfter.Seconds(wait), phone.Masked), 0);
}
