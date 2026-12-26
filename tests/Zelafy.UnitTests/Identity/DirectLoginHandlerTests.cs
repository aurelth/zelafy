using Zelafy.Identity.Application.Features.DirectLogin;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class DirectLoginHandlerTests
{
    private readonly IdentityWorld _world = new() { DirectLogin = { Enabled = true } };

    [Fact]
    public async Task ByDefault_NobodyEntersWithoutTheCode()
    {
        var world = new IdentityWorld();

        var result = await world.EnterDirectly();

        result.Error.Should().Be(IdentityErrors.DirectLoginUnavailable);
        world.Users.Items.Should().BeEmpty();
        world.Sessions.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ANewPhone_CreatesTheUserAndOpensASession_WithoutSendingACode()
    {
        var result = await _world.EnterDirectly();

        result.Value.Status.Should().Be(DirectLoginStatus.Accepted);
        var session = result.Value.Session!;
        session.IsNewUser.Should().BeTrue();
        session.ProfileComplete.Should().BeFalse();

        var user = _world.Users.Items.Should().ContainSingle().Subject;
        user.Phone.E164.Should().Be(IdentityWorld.PhoneE164);
        user.Id.Should().Be(session.UserId);
        _world.Sessions.Items.Should().ContainSingle().Which.UserId.Should().Be(user.Id);
        _world.Sender.Sent.Should().BeEmpty();
        _world.Challenges.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AKnownPhone_ReusesTheUserAndRecordsTheLogin()
    {
        var first = await _world.SignIn();
        await _world.CompleteProfile(first.UserId);
        _world.Clock.Advance(TimeSpan.FromMinutes(2));

        var session = (await _world.EnterDirectly()).Value.Session!;

        session.UserId.Should().Be(first.UserId);
        session.IsNewUser.Should().BeFalse();
        session.ProfileComplete.Should().BeTrue();
        _world.Users.Updated.Should().ContainSingle().Which.LastLoginAt.Should().Be(IdentityWorld.Start + TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task AnAdmin_NeedsTheCode_AndNothingIsOpened()
    {
        var first = await _world.SignIn();
        await _world.CompleteProfile(first.UserId);
        _world.Users.Items.Single().GrantRole(UserRole.Admin);

        var result = await _world.EnterDirectly();

        result.Value.Should().Be(new DirectLoginResult(DirectLoginStatus.CodeRequired, null));
        _world.Sessions.Items.Should().ContainSingle("só a do login com código");
        _world.Users.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task AnInvalidPhone_IsRefused()
    {
        var result = await _world.EnterDirectly("123");

        result.Error.Should().Be(IdentityErrors.InvalidPhone);
        _world.Users.Items.Should().BeEmpty();
    }
}
