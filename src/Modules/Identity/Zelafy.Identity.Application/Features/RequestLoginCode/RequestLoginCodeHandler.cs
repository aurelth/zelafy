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

        var blocked = await BlockedBy(phone, policy, now, cancellationToken);
        if (blocked is not null)
        {
            return blocked;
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

        return new LoginCodeRequest(LoginCodeRequestStatus.Sent, RetryAfter.Seconds(policy.ResendInterval), phone.Masked);
    }

    private async Task<LoginCodeRequest?> BlockedBy(
        PhoneNumber phone,
        OtpOptions policy,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var latest = await challenges.FindLatest(phone, cancellationToken);

        if (latest is { LockedUntil: { } lockedUntil } && latest.IsLocked(now))
        {
            return Blocked(LoginCodeRequestStatus.Locked, lockedUntil - now, phone);
        }

        if (latest is not null && latest.CreatedAt + policy.ResendInterval > now)
        {
            return Blocked(LoginCodeRequestStatus.WaitToResend, latest.CreatedAt + policy.ResendInterval - now, phone);
        }

        var recent = await challenges.CreatedSince(phone, now - RequestWindow, cancellationToken);
        if (recent.Count >= policy.MaxRequestsPerHour)
        {
            // Libera quando o pedido mais antigo que ainda conta sair da janela de uma hora.
            var oldestThatCounts = recent[recent.Count - policy.MaxRequestsPerHour];
            return Blocked(LoginCodeRequestStatus.TooManyRequests, oldestThatCounts + RequestWindow - now, phone);
        }

        return null;
    }

    private static LoginCodeRequest Blocked(LoginCodeRequestStatus status, TimeSpan wait, PhoneNumber phone)
        => new(status, RetryAfter.Seconds(wait), phone.Masked);
}
