using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

public class UserProfileTests
{
    private static readonly DateTimeOffset Joined = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Joined.AddMinutes(3);

    private static User NewUser() => User.Register(Guid.NewGuid(), PhoneNumber.Create(IdentityWorld.Phone).Value, Joined);

    private static PersonName Name(string value = "Maria Souza") => PersonName.Create(value).Value;

    [Fact]
    public void ANewUser_HasNoProfileYet()
    {
        var user = NewUser();

        user.Name.Should().BeNull();
        user.Roles.Should().BeEmpty();
        user.TermsVersion.Should().BeNull();
        user.TermsAcceptedAt.Should().BeNull();
        user.IsProfileComplete.Should().BeFalse();
    }

    [Fact]
    public void CompletingTheProfile_StoresTheNameTheStartingRoleAndTheAcceptance()
    {
        var user = NewUser();

        var result = user.CompleteProfile(Name(), UserRole.Professional, "rascunho-1", Later);

        result.IsSuccess.Should().BeTrue();
        user.Name.Should().Be(Name());
        user.Roles.Should().Equal(UserRole.Professional);
        user.TermsVersion.Should().Be("rascunho-1");
        user.TermsAcceptedAt.Should().Be(Later);
        user.IsProfileComplete.Should().BeTrue();
    }

    [Fact]
    public void CompletingTheProfile_DoesNotTouchTheLoginData()
    {
        var user = NewUser();

        user.CompleteProfile(Name(), UserRole.Client, "v1", Later);

        user.CreatedAt.Should().Be(Joined);
        user.LastLoginAt.Should().Be(Joined);
        user.Phone.E164.Should().Be(IdentityWorld.PhoneE164);
    }

    [Theory]
    [InlineData(UserRole.Client)]
    [InlineData(UserRole.Professional)]
    public void CompletingTwice_IsAConflict_AndChangesNothing(UserRole second)
    {
        var user = NewUser();
        user.CompleteProfile(Name("Maria Souza"), UserRole.Client, "v1", Later);

        var result = user.CompleteProfile(Name("Outra Pessoa"), second, "v2", Later.AddHours(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ProfileAlreadyCompleted);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        user.Name!.Value.Should().Be("Maria Souza");
        user.Roles.Should().Equal(UserRole.Client);
        user.TermsVersion.Should().Be("v1");
        user.TermsAcceptedAt.Should().Be(Later);
    }

    [Fact]
    public void Renaming_ChangesOnlyTheName()
    {
        var user = NewUser();
        user.CompleteProfile(Name("Maria Souza"), UserRole.Professional, "v1", Later);

        var result = user.Rename(Name("Maria de Souza Lima"));

        result.IsSuccess.Should().BeTrue();
        user.Name!.Value.Should().Be("Maria de Souza Lima");
        user.Roles.Should().Equal(UserRole.Professional);
        user.TermsVersion.Should().Be("v1");
        user.TermsAcceptedAt.Should().Be(Later);
        user.LastLoginAt.Should().Be(Joined);
        user.Phone.E164.Should().Be(IdentityWorld.PhoneE164);
    }

    [Fact]
    public void Renaming_ToTheSameName_IsASuccessThatChangesNothing()
    {
        var user = NewUser();
        user.CompleteProfile(Name("Maria Souza"), UserRole.Client, "v1", Later);

        var result = user.Rename(Name("Maria Souza"));

        result.IsSuccess.Should().BeTrue();
        user.Name!.Value.Should().Be("Maria Souza");
    }

    [Fact]
    public void Renaming_BeforeTheSignUpIsDone_IsAConflict_AndTheUserStaysWithoutName()
    {
        var user = NewUser();

        var result = user.Rename(Name());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        user.Name.Should().BeNull();
        user.IsProfileComplete.Should().BeFalse();
        user.TermsVersion.Should().BeNull();
    }

    [Fact]
    public void RenamingToANullName_IsAProgrammingError_AndKeepsTheName()
    {
        var user = NewUser();
        user.CompleteProfile(Name("Maria Souza"), UserRole.Client, "v1", Later);

        var act = () => user.Rename(null!);

        act.Should().Throw<ArgumentNullException>();
        user.Name!.Value.Should().Be("Maria Souza");
    }

    [Fact]
    public void ANullName_IsAProgrammingError()
    {
        var act = () => NewUser().CompleteProfile(null!, UserRole.Client, "v1", Later);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankTermsVersion_IsAProgrammingError_AndTheUserStaysIncomplete(string? version)
    {
        var user = NewUser();

        var act = () => user.CompleteProfile(Name(), UserRole.Client, version!, Later);

        act.Should().Throw<ArgumentException>();
        user.IsProfileComplete.Should().BeFalse();
        user.Roles.Should().BeEmpty();
    }

    [Fact]
    public void TheTermsVersion_CannotBeLongerThanTheColumn()
    {
        User.MaxTermsVersionLength.Should().Be(32);
        var user = NewUser();

        var tooLong = () => user.CompleteProfile(Name(), UserRole.Client, new string('v', 33), Later);
        var exact = () => NewUser().CompleteProfile(Name(), UserRole.Client, new string('v', 32), Later);

        tooLong.Should().Throw<ArgumentOutOfRangeException>();
        user.IsProfileComplete.Should().BeFalse();
        exact.Should().NotThrow();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void ARoleThatDoesNotExist_IsAProgrammingError_AndTheUserStaysIncomplete(int value)
    {
        var user = NewUser();

        var act = () => user.CompleteProfile(Name(), (UserRole)value, "v1", Later);

        act.Should().Throw<ArgumentOutOfRangeException>();
        user.IsProfileComplete.Should().BeFalse();
        user.Roles.Should().BeEmpty();
    }

    [Fact]
    public void TheAdmin_CanNeverBeTheStartingRole_AndTheUserStaysIncomplete()
    {
        var user = NewUser();

        var act = () => user.CompleteProfile(Name(), UserRole.Admin, "v1", Later);

        act.Should().Throw<ArgumentOutOfRangeException>();
        user.IsProfileComplete.Should().BeFalse();
        user.Roles.Should().BeEmpty();
    }

    [Fact]
    public void TheRoles_CannotBeChangedFromOutside()
    {
        var user = NewUser();
        user.CompleteProfile(Name(), UserRole.Client, "v1", Later);

        var collection = user.Roles.Should().BeAssignableTo<ICollection<UserRole>>().Subject;
        var add = () => collection.Add(UserRole.Professional);

        collection.IsReadOnly.Should().BeTrue();
        add.Should().Throw<NotSupportedException>();
        user.Roles.Should().Equal(UserRole.Client);
    }

    [Fact]
    public void TwoUsers_NeverShareTheirRoles()
    {
        var first = NewUser();
        var second = NewUser();

        first.CompleteProfile(Name(), UserRole.Professional, "v1", Later);

        second.Roles.Should().BeEmpty();
    }

    [Fact]
    public void RecordingALogin_KeepsTheProfile()
    {
        var user = NewUser();
        user.CompleteProfile(Name(), UserRole.Client, "v1", Later);

        user.RecordLogin(Later.AddDays(1));

        user.LastLoginAt.Should().Be(Later.AddDays(1));
        user.IsProfileComplete.Should().BeTrue();
        user.Roles.Should().Equal(UserRole.Client);
    }
}
