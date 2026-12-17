using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserGrantRoleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static User ASignedUpClient()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "teste-1", Now).IsSuccess.Should().BeTrue();
        return user;
    }

    [Fact]
    public void AClient_CanBecomeAProfessionalToo_KeepingTheFirstRoleFirst()
    {
        var user = ASignedUpClient();

        var result = user.GrantRole(UserRole.Professional);

        result.IsSuccess.Should().BeTrue();
        user.Roles.Should().Equal(UserRole.Client, UserRole.Professional);
    }

    [Fact]
    public void GrantingARoleThePersonAlreadyHas_SucceedsAndDoesNotRepeatIt()
    {
        var user = ASignedUpClient();
        user.GrantRole(UserRole.Professional);

        var again = user.GrantRole(UserRole.Professional);
        var sameAsStarted = user.GrantRole(UserRole.Client);

        again.IsSuccess.Should().BeTrue();
        sameAsStarted.IsSuccess.Should().BeTrue();
        user.Roles.Should().Equal(UserRole.Client, UserRole.Professional);
    }

    [Fact]
    public void BeforeTheSignUpIsComplete_NoRoleCanBeGranted()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);

        var result = user.GrantRole(UserRole.Professional);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        user.Roles.Should().BeEmpty("os papéis nascem junto com o nome e o aceite dos termos");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    public void ARoleThatDoesNotExist_IsAProgrammingError(int value)
    {
        var user = ASignedUpClient();

        var act = () => user.GrantRole((UserRole)value);

        act.Should().Throw<ArgumentOutOfRangeException>();
        user.Roles.Should().Equal(UserRole.Client);
    }

    [Fact]
    public void TheAdmin_IsGrantedLikeAnyOtherRole_AndOnlyAfterTheSignUpIsComplete()
    {
        var incomplete = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);
        var complete = ASignedUpClient();

        var tooEarly = incomplete.GrantRole(UserRole.Admin);
        var granted = complete.GrantRole(UserRole.Admin);

        tooEarly.IsFailure.Should().BeTrue();
        incomplete.Roles.Should().BeEmpty();
        granted.IsSuccess.Should().BeTrue();
        complete.Roles.Should().Equal(UserRole.Client, UserRole.Admin);
    }

    [Fact]
    public void GrantingARole_DoesNotTouchTheNameTheAcceptanceOrTheLogin()
    {
        var user = ASignedUpClient();

        user.GrantRole(UserRole.Professional);

        user.Name!.Value.Should().Be("Maria Souza");
        user.TermsVersion.Should().Be("teste-1");
        user.TermsAcceptedAt.Should().Be(Now);
        user.LastLoginAt.Should().Be(Now);
    }
}
