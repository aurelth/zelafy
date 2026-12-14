using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Application.Features.VerifyLoginCode;

internal sealed class VerifyLoginCodeHandler(
    ILoginChallengeRepository challenges,
    IUserRepository users,
    IOtpCodes codes,
    SessionIssuer sessionIssuer,
    IOptions<OtpOptions> options,
    TimeProvider time)
    : ICommandHandler<VerifyLoginCodeCommand, LoginCodeVerification>
{
    public async Task<Result<LoginCodeVerification>> Handle(VerifyLoginCodeCommand command, CancellationToken cancellationToken)
    {
        var parsed = PhoneNumber.Create(command.Phone);
        if (parsed.IsFailure)
        {
            return Result.Failure<LoginCodeVerification>(parsed.Error);
        }

        var phone = parsed.Value;
        var policy = options.Value;
        var now = time.GetUtcNow();

        var challenge = await challenges.FindLatest(phone, cancellationToken);
        if (challenge is null)
        {
            return Expired();
        }

        var matches = CodeMatches(challenge, codes.Hash(phone, command.Code));
        var verification = challenge.Verify(matches, now, policy.MaxAttempts, policy.LockDuration);

        // A tentativa conta mesmo quando o código está errado: sem gravar, o limite de tentativas não valeria.
        await challenges.Update(challenge, cancellationToken);

        return verification switch
        {
            ChallengeVerification.Accepted => await OpenSession(phone, now, cancellationToken),
            ChallengeVerification.Rejected => new LoginCodeVerification(
                LoginCodeVerificationStatus.Rejected,
                Math.Max(0, policy.MaxAttempts - challenge.FailedAttempts),
                0,
                null),
            ChallengeVerification.Locked => new LoginCodeVerification(
                LoginCodeVerificationStatus.Locked,
                0,
                RetryAfter.Seconds(challenge.LockedUntil!.Value - now),
                null),
            _ => Expired(),
        };
    }

    private static bool CodeMatches(LoginChallenge challenge, string candidateHash)
        => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(challenge.CodeHash),
            Encoding.UTF8.GetBytes(candidateHash));

    private static LoginCodeVerification Expired()
        => new(LoginCodeVerificationStatus.Expired, 0, 0, null);

    private async Task<LoginCodeVerification> OpenSession(PhoneNumber phone, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var user = await users.FindByPhone(phone, cancellationToken);
        var isNewUser = user is null;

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

        return new LoginCodeVerification(
            LoginCodeVerificationStatus.Accepted,
            0,
            0,
            new Session(user.Id, isNewUser, user.IsProfileComplete, tokens));
    }
}
