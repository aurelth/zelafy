using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class LoginChallengeTests
{
    private static readonly DateTimeOffset Now = IdentityWorld.Start;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Lock = TimeSpan.FromMinutes(15);
    private static readonly PhoneNumber Phone = PhoneNumber.Create(IdentityWorld.Phone).Value;

    private static LoginChallenge Issue() => LoginChallenge.Issue(Guid.NewGuid(), Phone, "hash", Now, Lifetime);

    private static ChallengeVerification Try(LoginChallenge challenge, bool matches, TimeSpan after = default)
        => challenge.Verify(matches, Now + after, maxAttempts: 3, Lock);

    [Fact]
    public void ANewChallenge_ExpiresAfterItsLifetimeAndHasNoAttempts()
    {
        var challenge = Issue();

        challenge.CreatedAt.Should().Be(Now);
        challenge.ExpiresAt.Should().Be(Now + Lifetime);
        challenge.FailedAttempts.Should().Be(0);
        challenge.ConsumedAt.Should().BeNull();
        challenge.LockedUntil.Should().BeNull();
    }

    [Fact]
    public void ACorrectCode_IsAcceptedAndConsumesTheChallenge()
    {
        var challenge = Issue();

        Try(challenge, matches: true).Should().Be(ChallengeVerification.Accepted);

        challenge.ConsumedAt.Should().Be(Now);
    }

    [Fact]
    public void AConsumedChallenge_DoesNotWorkAgain()
    {
        var challenge = Issue();
        Try(challenge, matches: true);

        Try(challenge, matches: true).Should().Be(ChallengeVerification.Expired);
    }

    [Fact]
    public void AWrongCode_IsRejectedAndCountsAsAnAttempt()
    {
        var challenge = Issue();

        Try(challenge, matches: false).Should().Be(ChallengeVerification.Rejected);

        challenge.FailedAttempts.Should().Be(1);
        challenge.ConsumedAt.Should().BeNull();
    }

    [Fact]
    public void TheLastAllowedWrongCode_LocksTheChallenge()
    {
        var challenge = Issue();
        Try(challenge, matches: false);
        Try(challenge, matches: false);

        Try(challenge, matches: false).Should().Be(ChallengeVerification.Locked);

        challenge.LockedUntil.Should().Be(Now + Lock);
    }

    [Fact]
    public void ALockedChallenge_RefusesEvenTheCorrectCodeAndKeepsCounting()
    {
        var challenge = LockedChallenge();

        Try(challenge, matches: true, after: TimeSpan.FromMinutes(1)).Should().Be(ChallengeVerification.Locked);

        challenge.FailedAttempts.Should().Be(3);
        challenge.ConsumedAt.Should().BeNull();
    }

    [Fact]
    public void ALockedChallenge_NeverWorksAgain_EvenWhenTheLockEnds()
    {
        var challenge = LockedChallenge();

        Try(challenge, matches: true, after: Lock).Should().Be(ChallengeVerification.Expired);
        challenge.IsLocked(Now + Lock).Should().BeFalse();
        challenge.IsLocked(Now + Lock - TimeSpan.FromTicks(1)).Should().BeTrue();
    }

    [Fact]
    public void ACorrectCodeAfterWrongOnes_IsStillAccepted()
    {
        var challenge = Issue();
        Try(challenge, matches: false);
        Try(challenge, matches: false);

        Try(challenge, matches: true).Should().Be(ChallengeVerification.Accepted);
    }

    [Fact]
    public void TheChallenge_ExpiresExactlyAtItsExpiration()
    {
        Try(Issue(), matches: true, after: Lifetime - TimeSpan.FromTicks(1)).Should().Be(ChallengeVerification.Accepted);
        Try(Issue(), matches: true, after: Lifetime).Should().Be(ChallengeVerification.Expired);
    }

    [Fact]
    public void AnExpiredChallenge_DoesNotCountAttempts()
    {
        var challenge = Issue();

        Try(challenge, matches: false, after: Lifetime).Should().Be(ChallengeVerification.Expired);

        challenge.FailedAttempts.Should().Be(0);
    }

    [Fact]
    public void TheMaximumOfAttemptsIsConfigurable()
    {
        var challenge = Issue();

        challenge.Verify(false, Now, maxAttempts: 1, Lock).Should().Be(ChallengeVerification.Locked);
    }

    [Fact]
    public void Issue_RefusesMissingData()
    {
        var withoutPhone = () => LoginChallenge.Issue(Guid.NewGuid(), null!, "hash", Now, Lifetime);
        var withoutHash = () => LoginChallenge.Issue(Guid.NewGuid(), Phone, " ", Now, Lifetime);

        withoutPhone.Should().Throw<ArgumentNullException>();
        withoutHash.Should().Throw<ArgumentException>();
    }

    private static LoginChallenge LockedChallenge()
    {
        var challenge = Issue();
        Try(challenge, matches: false);
        Try(challenge, matches: false);
        Try(challenge, matches: false);
        return challenge;
    }

    [Fact]
    public void ALockedChallenge_NeverWorksAgainEvenWhenTheLockEndsBeforeTheCodeExpires()
    {
        // O bloqueio (1 min) acaba antes de o código vencer (5 min): o código certo continua recusado.
        var shortLock = TimeSpan.FromMinutes(1);
        var challenge = Issue();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            challenge.Verify(codeMatches: false, Now, maxAttempts: 3, shortLock);
        }

        var afterTheLock = challenge.Verify(codeMatches: true, Now + TimeSpan.FromMinutes(2), maxAttempts: 3, shortLock);

        afterTheLock.Should().Be(ChallengeVerification.Expired);
        challenge.ConsumedAt.Should().BeNull();
    }
}
