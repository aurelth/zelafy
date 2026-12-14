using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class VerifyLoginCodeHandlerTests
{
    private static async Task<IdentityWorld> WorldWithACodeRequested()
    {
        var world = new IdentityWorld();
        await world.RequestCode();
        return world;
    }

    [Fact]
    public async Task TheCorrectCode_OpensASessionAndCreatesTheUser()
    {
        var world = await WorldWithACodeRequested();

        var verification = await world.Confirm(world.LastSentCode);

        verification.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
        var session = verification.Session!;
        session.IsNewUser.Should().BeTrue();

        var user = world.Users.Items.Should().ContainSingle().Subject;
        user.Phone.E164.Should().Be(IdentityWorld.PhoneE164);
        user.Id.Should().Be(session.UserId);

        session.Tokens.AccessToken.Should().Be($"access:{user.Id}");
        session.Tokens.AccessTokenExpiresAt.Should().Be(IdentityWorld.Start + FakeAccessTokens.Lifetime);
        session.Tokens.RefreshToken.Should().Be("refresh-1");
        session.Tokens.RefreshTokenExpiresAt.Should().Be(IdentityWorld.Start + TimeSpan.FromDays(7));

        var stored = world.Sessions.Items.Should().ContainSingle().Subject;
        stored.TokenHash.Should().Be(world.RefreshTokens.Hash("refresh-1"));
        stored.UserId.Should().Be(user.Id);
    }

    [Fact]
    public async Task ASecondLogin_ReusesTheUserAndIsNotNew()
    {
        var world = new IdentityWorld();
        var first = await world.SignIn();
        world.Clock.Advance(TimeSpan.FromMinutes(2));

        var second = await world.SignIn();

        second.IsNewUser.Should().BeFalse();
        second.UserId.Should().Be(first.UserId);
        world.Users.Items.Should().ContainSingle().Which.LastLoginAt.Should().Be(IdentityWorld.Start + TimeSpan.FromMinutes(2));
        world.Sessions.Items.Select(session => session.FamilyId).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public async Task AWrongCode_IsRejectedWithTheAttemptsLeftAndOpensNothing()
    {
        var world = await WorldWithACodeRequested();

        var verification = await world.Confirm(IdentityWorldExtensions.WrongCode);

        verification.Status.Should().Be(LoginCodeVerificationStatus.Rejected);
        verification.AttemptsLeft.Should().Be(2);
        verification.Session.Should().BeNull();
        world.Challenges.Items.Single().FailedAttempts.Should().Be(1);
        world.Users.Items.Should().BeEmpty();
        world.Sessions.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task TheLastWrongCode_LocksThePhoneForTheConfiguredTime()
    {
        var world = new IdentityWorld();

        var verification = await world.LockThePhone();

        verification.Status.Should().Be(LoginCodeVerificationStatus.Locked);
        verification.AttemptsLeft.Should().Be(0);
        verification.RetryAfterSeconds.Should().Be(15 * 60);
        verification.Session.Should().BeNull();
    }

    [Fact]
    public async Task AfterTheLock_EvenTheCorrectCodeIsRefusedUntilThePauseEnds()
    {
        var world = new IdentityWorld();
        await world.LockThePhone();
        world.Clock.Advance(TimeSpan.FromMinutes(5));

        var duringThePause = await world.Confirm(world.LastSentCode);
        world.Clock.Advance(TimeSpan.FromMinutes(10));
        var afterThePause = await world.Confirm(world.LastSentCode);

        duringThePause.Status.Should().Be(LoginCodeVerificationStatus.Locked);
        duringThePause.RetryAfterSeconds.Should().Be(10 * 60);
        afterThePause.Status.Should().Be(LoginCodeVerificationStatus.Expired);
        world.Sessions.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutARequestedCode_TheCodeIsExpired()
    {
        var world = new IdentityWorld();

        var verification = await world.Confirm("123456");

        verification.Status.Should().Be(LoginCodeVerificationStatus.Expired);
        world.Users.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AnExpiredCode_IsRefused()
    {
        var world = await WorldWithACodeRequested();
        world.Clock.Advance(TimeSpan.FromMinutes(5));

        var verification = await world.Confirm(world.LastSentCode);

        verification.Status.Should().Be(LoginCodeVerificationStatus.Expired);
        world.Sessions.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ACode_WorksOnlyOnce()
    {
        var world = await WorldWithACodeRequested();
        await world.Confirm(world.LastSentCode);

        var again = await world.Confirm(world.LastSentCode);

        again.Status.Should().Be(LoginCodeVerificationStatus.Expired);
        world.Sessions.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task TheCodeOfAnotherPhone_DoesNotWork()
    {
        var world = await WorldWithACodeRequested();
        await world.RequestCode(IdentityWorld.OtherPhone);
        var codeOfTheOtherPhone = world.LastSentCode;

        var verification = await world.Confirm(codeOfTheOtherPhone, IdentityWorld.Phone);

        verification.Status.Should().Be(LoginCodeVerificationStatus.Rejected);
    }

    [Fact]
    public async Task WrongAttemptsBeforeTheCorrectCode_DoNotPreventTheLogin()
    {
        var world = await WorldWithACodeRequested();
        await world.Confirm(IdentityWorldExtensions.WrongCode);
        await world.Confirm(IdentityWorldExtensions.WrongCode);

        var verification = await world.Confirm(world.LastSentCode);

        verification.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
    }

    [Fact]
    public async Task ThePhone_IsNormalizedBeforeLookingForTheCode()
    {
        var world = await WorldWithACodeRequested();

        var verification = await world.Confirm(world.LastSentCode, "+55 47 991234567");

        verification.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
    }

    [Fact]
    public async Task AnInvalidPhone_FailsWithTheValidationError()
    {
        var world = new IdentityWorld();

        var result = await world.VerifyHandler().Handle(new VerifyLoginCodeCommand("123", "123456"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidPhone);
    }

    [Fact]
    public async Task TheFirstLogin_SaysTheProfileIsNotCompleteYet()
    {
        var world = await WorldWithACodeRequested();

        var session = (await world.Confirm(world.LastSentCode)).Session!;

        session.IsNewUser.Should().BeTrue();
        session.ProfileComplete.Should().BeFalse();
    }

    [Fact]
    public async Task SomeoneWhoLeftBeforeFinishingTheSignUp_ComesBackToTheSignUp()
    {
        var world = new IdentityWorld();
        await world.SignIn();
        world.Clock.Advance(TimeSpan.FromMinutes(5));

        var again = await world.SignIn();

        again.IsNewUser.Should().BeFalse("o usuário já existe");
        again.ProfileComplete.Should().BeFalse("mas o cadastro nunca foi concluído, e a tela precisa levá-lo até ele");
    }

    [Fact]
    public async Task SomeoneWithTheProfileComplete_LogsInStraightIntoTheApp()
    {
        var world = new IdentityWorld();
        var first = await world.SignIn();
        await world.CompleteProfile(first.UserId, "Maria Souza", "professional");
        world.Clock.Advance(TimeSpan.FromMinutes(5));

        var again = await world.SignIn();

        again.UserId.Should().Be(first.UserId);
        again.IsNewUser.Should().BeFalse();
        again.ProfileComplete.Should().BeTrue();
        again.Tokens.AccessToken.Should().Be($"access:{first.UserId}:professional", "o token do login já leva o papel");
    }
}
