using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

public class UpdateProfileHandlerTests
{
    private static async Task<(IdentityWorld World, Guid UserId)> ASignedUpUser(string role = "client")
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        await world.CompleteProfile(session.UserId, "Maria Souza", role);
        return (world, session.UserId);
    }

    [Fact]
    public async Task ChangingTheName_SavesTheUserOnce()
    {
        var (world, userId) = await ASignedUpUser();
        var savedBefore = world.Users.ProfilesUpdated.Count;

        var result = await world.Rename(userId, "Maria de Souza Lima");

        result.IsSuccess.Should().BeTrue();
        var user = world.Users.Items.Should().ContainSingle().Subject;
        user.Name!.Value.Should().Be("Maria de Souza Lima");
        world.Users.ProfilesUpdated.Should().HaveCount(savedBefore + 1);
        world.Users.ProfilesUpdated[^1].Should().BeSameAs(user);
    }

    [Fact]
    public async Task TheAnswer_ShowsThePersonAsTheyAreNow_WithTheRolesTheyAlreadyHad()
    {
        var (world, userId) = await ASignedUpUser("professional");

        var shown = (await world.Rename(userId, "Maria de Souza Lima")).Value;

        shown.Id.Should().Be(userId);
        shown.Name.Should().Be("Maria de Souza Lima");
        shown.Roles.Should().Equal("professional");
        shown.ProfileComplete.Should().BeTrue();
        shown.MaskedPhone.Should().Be("(47) 9****-4567");
    }

    [Fact]
    public async Task ChangingTheName_DoesNotTouchTheRolesTheAcceptanceOrTheLogin()
    {
        var (world, userId) = await ASignedUpUser("professional");
        var user = world.Users.Items.Single();
        var accepted = user.TermsAcceptedAt;
        var lastLogin = user.LastLoginAt;
        world.Clock.Advance(TimeSpan.FromDays(3));
        world.Terms.Version = "2027-01";

        await world.Rename(userId, "Maria de Souza Lima");

        user.Roles.Should().Equal(UserRole.Professional);
        user.TermsVersion.Should().Be("teste-1", "a troca de nome não é um novo aceite dos termos");
        user.TermsAcceptedAt.Should().Be(accepted);
        user.LastLoginAt.Should().Be(lastLogin);
    }

    [Fact]
    public async Task TheNameIsStoredNormalized()
    {
        var (world, userId) = await ASignedUpUser();

        await world.Rename(userId, "  maria   da  José ");

        world.Users.Items.Single().Name!.Value.Should().Be("maria da José");
    }

    [Fact]
    public async Task TheUser_IsReadWithTheLock_SoTwoChangesDoNotRunTogether()
    {
        var (world, userId) = await ASignedUpUser();
        var lockedBefore = world.Users.LockedReads;

        await world.Rename(userId, "Maria de Souza Lima");

        world.Users.LockedReads.Should().Be(lockedBefore + 1);
    }

    [Fact]
    public async Task TheLoginRecord_IsNotTheWayTheNameIsSaved()
    {
        var (world, userId) = await ASignedUpUser();
        var loginUpdates = world.Users.Updated.Count;

        await world.Rename(userId, "Maria de Souza Lima");

        world.Users.Updated.Should().HaveCount(loginUpdates);
    }

    [Fact]
    public async Task AUserWhoHasNotFinishedTheSignUp_IsAConflict_AndNothingIsSaved()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var result = await world.Rename(session.UserId, "Maria Souza");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        world.Users.ProfilesUpdated.Should().BeEmpty();
        world.Users.Items.Single().Name.Should().BeNull();
    }

    [Fact]
    public async Task AUserThatDoesNotExistAnymore_IsAnInvalidSession_AndNothingIsSaved()
    {
        var world = new IdentityWorld();

        var result = await world.Rename(Guid.NewGuid(), "Maria Souza");

        result.Error.Should().Be(IdentityErrors.SessionInvalid);
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        world.Users.ProfilesUpdated.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ana1")]
    public async Task AnInvalidName_IsRefusedBeforeTouchingTheUser_AndTheOldNameStays(string name)
    {
        var (world, userId) = await ASignedUpUser();
        var lockedBefore = world.Users.LockedReads;
        var savedBefore = world.Users.ProfilesUpdated.Count;

        var result = await world.Rename(userId, name);

        result.Error.Should().Be(IdentityErrors.InvalidName);
        world.Users.LockedReads.Should().Be(lockedBefore);
        world.Users.ProfilesUpdated.Should().HaveCount(savedBefore);
        world.Users.Items.Single().Name!.Value.Should().Be("Maria Souza");
    }
}
