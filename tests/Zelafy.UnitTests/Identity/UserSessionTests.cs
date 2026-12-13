using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserSessionTests
{
    private static readonly DateTimeOffset Now = IdentityWorld.Start;
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private static UserSession Start() => UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "hash", Now, Lifetime);

    [Fact]
    public void ANewSession_IsActiveUntilItsExpiration()
    {
        var session = Start();

        session.ExpiresAt.Should().Be(Now + Lifetime);
        session.StateAt(Now).Should().Be(SessionState.Active);
        session.StateAt(Now + Lifetime - TimeSpan.FromTicks(1)).Should().Be(SessionState.Active);
        session.StateAt(Now + Lifetime).Should().Be(SessionState.Expired);
    }

    [Fact]
    public void ARotatedSession_ReportsItAndCannotBeRotatedAgain()
    {
        var session = Start();

        session.MarkRotated(Now);

        session.RotatedAt.Should().Be(Now);
        session.StateAt(Now).Should().Be(SessionState.Rotated);
        var again = () => session.MarkRotated(Now);
        again.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AnExpiredOrRevokedSession_CannotBeRotated()
    {
        var expired = Start();
        var revoked = Start();
        revoked.Revoke(Now);

        var rotateExpired = () => expired.MarkRotated(Now + Lifetime);
        var rotateRevoked = () => revoked.MarkRotated(Now);

        rotateExpired.Should().Throw<InvalidOperationException>();
        rotateRevoked.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ARevokedSession_StaysRevokedAndKeepsTheFirstRevocationTime()
    {
        var session = Start();
        session.MarkRotated(Now);

        session.Revoke(Now + TimeSpan.FromMinutes(1));
        session.Revoke(Now + TimeSpan.FromMinutes(2));

        session.StateAt(Now).Should().Be(SessionState.Revoked);
        session.RevokedAt.Should().Be(Now + TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Start_RefusesAnEmptyHash()
    {
        var act = () => UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " ", Now, Lifetime);

        act.Should().Throw<ArgumentException>();
    }
}
