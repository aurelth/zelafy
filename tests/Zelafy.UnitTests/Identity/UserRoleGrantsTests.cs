using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserRoleGrantsTests
{
    private static async Task<(IdentityWorld World, Guid UserId)> ASignedUpUser(string role = "client")
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();
        await world.CompleteProfile(session.UserId, "Maria Souza", role);
        return (world, session.UserId);
    }

    private static IUserRoleGrants Grants(IdentityWorld world) => new UserRoleGrants(world.Users);

    [Fact]
    public async Task AClient_GetsTheProfessionalRole_AndItIsSavedOnce()
    {
        var (world, userId) = await ASignedUpUser();
        var savedBefore = world.Users.ProfilesUpdated.Count;

        var result = await Grants(world).GrantProfessional(userId, default);

        result.IsSuccess.Should().BeTrue();
        var user = world.Users.Items.Should().ContainSingle().Subject;
        user.Roles.Should().Equal(UserRole.Client, UserRole.Professional);
        world.Users.ProfilesUpdated.Should().HaveCount(savedBefore + 1);
        world.Users.ProfilesUpdated[^1].Should().BeSameAs(user);
    }

    [Fact]
    public async Task APersonWhoIsAlreadyAProfessional_SucceedsWithoutWritingAnything()
    {
        var (world, userId) = await ASignedUpUser("professional");
        var savedBefore = world.Users.ProfilesUpdated.Count;

        var result = await Grants(world).GrantProfessional(userId, default);

        result.IsSuccess.Should().BeTrue();
        world.Users.Items.Single().Roles.Should().Equal(UserRole.Professional);
        world.Users.ProfilesUpdated.Should().HaveCount(savedBefore, "o que não mudou não vai ao banco");
    }

    [Fact]
    public async Task AskingTwice_LeavesOneRoleAndOneWrite()
    {
        var (world, userId) = await ASignedUpUser();
        var savedBefore = world.Users.ProfilesUpdated.Count;

        await Grants(world).GrantProfessional(userId, default);
        var second = await Grants(world).GrantProfessional(userId, default);

        second.IsSuccess.Should().BeTrue();
        world.Users.Items.Single().Roles.Should().Equal(UserRole.Client, UserRole.Professional);
        world.Users.ProfilesUpdated.Should().HaveCount(savedBefore + 1);
    }

    [Fact]
    public async Task ThePerson_IsReadWithTheLock_SoTwoRequestsDoNotRunTogether()
    {
        var (world, userId) = await ASignedUpUser();
        var lockedBefore = world.Users.LockedReads;

        await Grants(world).GrantProfessional(userId, default);

        world.Users.LockedReads.Should().Be(lockedBefore + 1);
    }

    [Fact]
    public async Task APersonWhoDoesNotExistAnymore_GetsTheAnswerOfABadToken()
    {
        var world = new IdentityWorld();

        var result = await Grants(world).GrantProfessional(Guid.NewGuid(), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.SessionInvalid);
        world.Users.ProfilesUpdated.Should().BeEmpty();
    }

    [Fact]
    public async Task APersonWhoHasNotFinishedTheSignUp_IsToldToFinishItAndNothingIsSaved()
    {
        var world = new IdentityWorld();
        var session = await world.SignIn();

        var result = await Grants(world).GrantProfessional(session.UserId, default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        world.Users.Items.Single().Roles.Should().BeEmpty();
        world.Users.ProfilesUpdated.Should().BeEmpty();
    }

    [Fact]
    public async Task GrantingTheRole_DoesNotChangeTheNameNorTheAcceptance()
    {
        var (world, userId) = await ASignedUpUser();
        var user = world.Users.Items.Single();
        var accepted = user.TermsAcceptedAt;

        await Grants(world).GrantProfessional(userId, default);

        user.Name!.Value.Should().Be("Maria Souza");
        user.TermsVersion.Should().Be("teste-1");
        user.TermsAcceptedAt.Should().Be(accepted);
    }
}
