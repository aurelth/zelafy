using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

public class CompleteProfileHandlerTests
{
    [Fact]
    public async Task ANewUser_CompletesTheProfile_AndTheUserIsSavedOnce()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        world.Clock.Advance(TimeSpan.FromMinutes(2));

        var result = await world.CompleteProfile(session.UserId, "Maria Souza", "professional");

        result.IsSuccess.Should().BeTrue();
        var user = world.Users.Items.Should().ContainSingle().Subject;
        user.Name!.Value.Should().Be("Maria Souza");
        user.Roles.Should().Equal(UserRole.Professional);
        user.TermsVersion.Should().Be("teste-1");
        user.TermsAcceptedAt.Should().Be(world.Clock.GetUtcNow());
        world.Users.ProfilesUpdated.Should().ContainSingle().Which.Should().BeSameAs(user);
    }

    [Fact]
    public async Task TheAnswer_ShowsThePersonAsTheyAreNow()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var completed = (await world.CompleteProfile(session.UserId, "Maria Souza", "client")).Value;

        completed.User.Id.Should().Be(session.UserId);
        completed.User.Name.Should().Be("Maria Souza");
        completed.User.Roles.Should().Equal("client");
        completed.User.ProfileComplete.Should().BeTrue();
        completed.User.MaskedPhone.Should().Be("(47) 9****-4567");
    }

    [Fact]
    public async Task TheNewAccessToken_IsIssuedAfterTheRoleExists_SoItCarriesIt()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        session.Tokens.AccessToken.Should().Be($"access:{session.UserId}", "antes do cadastro o token não tem papéis");

        var completed = (await world.CompleteProfile(session.UserId, "Maria Souza", "professional")).Value;

        completed.AccessToken.Should().Be($"access:{session.UserId}:professional");
        completed.AccessTokenExpiresAt.Should().Be(world.Clock.GetUtcNow() + FakeAccessTokens.Lifetime);
    }

    [Fact]
    public async Task TheUser_IsReadWithTheLock_SoTwoSubmissionsDoNotRunTogether()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        await world.CompleteProfile(session.UserId);

        world.Users.LockedReads.Should().Be(1);
    }

    [Fact]
    public async Task TheNameIsStoredNormalized_ButNeverRewritten()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        await world.CompleteProfile(session.UserId, "  maria   da  José ", "client");

        world.Users.Items.Single().Name!.Value.Should().Be("maria da José");
    }

    [Fact]
    public async Task TheTermsVersion_ComesFromTheConfiguration()
    {
        var world = new IdentityWorld();
        world.Terms.Version = "2027-01";
        var session = await world.SignIn();

        await world.CompleteProfile(session.UserId);

        world.Users.Items.Single().TermsVersion.Should().Be("2027-01");
    }

    [Fact]
    public async Task CompletingTwice_IsAConflict_AndTheSecondSubmissionSavesNothing()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        await world.CompleteProfile(session.UserId, "Maria Souza", "client");

        var second = await world.CompleteProfile(session.UserId, "Outra Pessoa", "professional");

        second.IsFailure.Should().BeTrue();
        second.Error.Should().Be(IdentityErrors.ProfileAlreadyCompleted);
        world.Users.ProfilesUpdated.Should().ContainSingle();
        var user = world.Users.Items.Single();
        user.Name!.Value.Should().Be("Maria Souza");
        user.Roles.Should().Equal(UserRole.Client);
    }

    [Fact]
    public async Task AUserThatDoesNotExistAnymore_IsAnInvalidSession_AndNothingIsSaved()
    {
        var world = new IdentityWorld();

        var result = await world.CompleteProfile(Guid.NewGuid());

        result.Error.Should().Be(IdentityErrors.SessionInvalid);
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        world.Users.ProfilesUpdated.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ana1")]
    public async Task AnInvalidName_IsRefusedBeforeTouchingTheUser(string name)
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var result = await world.CompleteProfile(session.UserId, name);

        result.Error.Should().Be(IdentityErrors.InvalidName);
        world.Users.LockedReads.Should().Be(0);
        world.Users.ProfilesUpdated.Should().BeEmpty();
        world.Users.Items.Single().IsProfileComplete.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Client")]
    [InlineData("admin")]
    public async Task AnInvalidRole_IsRefusedBeforeTouchingTheUser(string role)
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var result = await world.CompleteProfile(session.UserId, "Maria Souza", role);

        result.Error.Should().Be(IdentityErrors.InvalidRole);
        world.Users.LockedReads.Should().Be(0);
        world.Users.ProfilesUpdated.Should().BeEmpty();
        world.Users.Items.Single().Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutTheAcceptedTerms_IsRefusedBeforeTouchingTheUser_AndNothingIsRecorded()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var result = await world.CompleteProfile(session.UserId, acceptedTerms: false);

        result.Error.Should().Be(IdentityErrors.TermsNotAccepted);
        world.Users.LockedReads.Should().Be(0);
        world.Users.ProfilesUpdated.Should().BeEmpty();
        var user = world.Users.Items.Single();
        user.IsProfileComplete.Should().BeFalse();
        user.TermsVersion.Should().BeNull();
        user.TermsAcceptedAt.Should().BeNull();
    }

    [Fact]
    public async Task TheProfile_CanBeCompletedAfterARefusedAcceptance()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        await world.CompleteProfile(session.UserId, acceptedTerms: false);

        var result = await world.CompleteProfile(session.UserId);

        result.IsSuccess.Should().BeTrue();
        world.Users.Items.Single().TermsVersion.Should().Be("teste-1");
    }

    [Fact]
    public async Task TheLoginRecord_IsNotTheWayTheProfileIsSaved()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        var loginUpdates = world.Users.Updated.Count;

        await world.CompleteProfile(session.UserId);

        world.Users.Updated.Should().HaveCount(loginUpdates, "o cadastro tem o seu próprio gravador");
    }
}
