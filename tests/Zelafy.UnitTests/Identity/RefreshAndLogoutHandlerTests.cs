using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class RefreshAndLogoutHandlerTests
{
    [Fact]
    public async Task AnActiveToken_IsRotatedIntoANewSessionOfTheSameFamily()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        world.Clock.Advance(TimeSpan.FromHours(1));

        var refresh = await world.Refresh(session.Tokens.RefreshToken);

        refresh.Status.Should().Be(SessionRefreshStatus.Refreshed);
        refresh.Tokens!.RefreshToken.Should().Be("refresh-2");
        refresh.Tokens.AccessToken.Should().Be($"access:{session.UserId}");
        refresh.Tokens.RefreshTokenExpiresAt.Should().Be(world.Clock.GetUtcNow() + TimeSpan.FromDays(7));

        var (previous, next) = (world.Sessions.Items[0], world.Sessions.Items[1]);
        previous.RotatedAt.Should().Be(world.Clock.GetUtcNow());
        next.FamilyId.Should().Be(previous.FamilyId);
        next.Id.Should().NotBe(previous.Id);
        next.TokenHash.Should().Be(world.RefreshTokens.Hash("refresh-2"));
    }

    [Fact]
    public async Task ManyRotations_KeepTheSameFamily()
    {
        var world = new IdentityWorld();
        var token = (await world.SignIn()).Tokens.RefreshToken;

        for (var rotation = 0; rotation < 3; rotation++)
        {
            token = (await world.Refresh(token)).Tokens!.RefreshToken;
        }

        world.Sessions.Items.Should().HaveCount(4);
        world.Sessions.Items.Select(session => session.FamilyId).Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task ARotatedTokenThatComesBack_RevokesTheWholeFamily()
    {
        var world = new IdentityWorld();
        var first = (await world.SignIn()).Tokens.RefreshToken;
        var second = (await world.Refresh(first)).Tokens!.RefreshToken;

        var reuse = await world.Refresh(first);
        var afterTheTheft = await world.Refresh(second);

        reuse.Status.Should().Be(SessionRefreshStatus.Rejected);
        afterTheTheft.Status.Should().Be(SessionRefreshStatus.Rejected);
        world.Sessions.Items.Should().OnlyContain(session => session.RevokedAt != null);
    }

    [Fact]
    public async Task AnUnknownToken_IsRejectedWithoutChangingAnything()
    {
        var world = new IdentityWorld();
        await world.SignIn();

        var refresh = await world.Refresh("does-not-exist");

        refresh.Status.Should().Be(SessionRefreshStatus.Rejected);
        refresh.Tokens.Should().BeNull();
        world.Sessions.Items.Should().ContainSingle().Which.RotatedAt.Should().BeNull();
    }

    [Fact]
    public async Task AnExpiredToken_IsRejectedAndTheFamilyIsLeftAlone()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        world.Clock.Advance(TimeSpan.FromDays(7));

        var refresh = await world.Refresh(session.Tokens.RefreshToken);

        refresh.Status.Should().Be(SessionRefreshStatus.Rejected);
        world.Sessions.Items.Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task ARevokedToken_IsRejected()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        world.Sessions.Items.Single().Revoke(world.Clock.GetUtcNow());

        (await world.Refresh(session.Tokens.RefreshToken)).Status.Should().Be(SessionRefreshStatus.Rejected);
    }

    [Fact]
    public async Task WhenTheUserNoLongerExists_TheTokenIsRejectedAndTheFamilyRevoked()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        world.Users.Items.Clear();

        var refresh = await world.Refresh(session.Tokens.RefreshToken);

        refresh.Status.Should().Be(SessionRefreshStatus.Rejected);
        world.Sessions.Items.Should().OnlyContain(item => item.RevokedAt != null);
    }

    [Fact]
    public async Task Logout_RevokesTheWholeFamily()
    {
        var world = new IdentityWorld();
        var first = (await world.SignIn()).Tokens.RefreshToken;
        var second = (await world.Refresh(first)).Tokens!.RefreshToken;

        var result = await world.LogoutHandler().Handle(new LogoutCommand(second), default);

        result.IsSuccess.Should().BeTrue();
        world.Sessions.Items.Should().OnlyContain(session => session.RevokedAt != null);
        (await world.Refresh(second)).Status.Should().Be(SessionRefreshStatus.Rejected);
    }

    [Fact]
    public async Task Logout_WithAnUnknownToken_AlsoSucceedsAndChangesNothing()
    {
        var world = new IdentityWorld();
        await world.SignIn();

        var result = await world.LogoutHandler().Handle(new LogoutCommand("does-not-exist"), default);

        result.IsSuccess.Should().BeTrue();
        world.Sessions.Items.Single().RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task Logout_TwiceKeepsTheFirstRevocationTime()
    {
        var world = new IdentityWorld();
        var token = (await world.SignIn()).Tokens.RefreshToken;
        await world.LogoutHandler().Handle(new LogoutCommand(token), default);
        var firstTime = world.Clock.GetUtcNow();
        world.Clock.Advance(TimeSpan.FromMinutes(1));

        var again = await world.LogoutHandler().Handle(new LogoutCommand(token), default);

        again.IsSuccess.Should().BeTrue();
        world.Sessions.Items.Single().RevokedAt.Should().Be(firstTime);
    }

    [Fact]
    public async Task Logout_EndsOnlyTheSessionOfThatLogin()
    {
        var world = new IdentityWorld();
        var first = await world.SignIn();
        world.Clock.Advance(TimeSpan.FromMinutes(2));
        var otherLogin = await world.SignIn();

        await world.LogoutHandler().Handle(new LogoutCommand(first.Tokens.RefreshToken), default);

        world.Sessions.Items.Single(session => session.TokenHash == world.RefreshTokens.Hash(otherLogin.Tokens.RefreshToken))
            .StateAt(world.Clock.GetUtcNow()).Should().Be(SessionState.Active);
    }

    [Fact]
    public async Task TheRefreshTokenLifetime_IsConfigurable()
    {
        var world = new IdentityWorld();
        world.SessionPolicy.RefreshTokenLifetime = TimeSpan.FromDays(1);

        var session = await world.SignIn();

        session.Tokens.RefreshTokenExpiresAt.Should().Be(IdentityWorld.Start + TimeSpan.FromDays(1));
    }

    [Fact]
    public async Task ARefreshedAccessToken_CarriesTheRolesTheUserHasNow()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        await world.CompleteProfile(session.UserId, "Maria Souza", "professional");

        var refresh = await world.Refresh(session.Tokens.RefreshToken);

        refresh.Tokens!.AccessToken.Should().Be($"access:{session.UserId}:professional");
    }
}
