using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class UserPhotoTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    private static User SomeoneNew() => User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);

    private static User ASignedUpUser()
    {
        var user = SomeoneNew();
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "teste-1", Now).IsSuccess.Should().BeTrue();
        return user;
    }

    [Fact]
    public void EveryoneStartsWithoutAPhoto_AndWithNothingToBeToldAboutIt()
    {
        var user = ASignedUpUser();

        user.PhotoId.Should().BeNull();
        user.PhotoKey.Should().BeNull();
        user.PhotoRemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public void ANewPhoto_ReplacesTheOne_AndTheKeyFollowsThePersonAndThePhoto()
    {
        var user = ASignedUpUser();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        user.ChangePhoto(first).IsSuccess.Should().BeTrue();
        user.PhotoKey.Should().Be($"profile-photos/{user.Id:N}/{first:N}");
        user.ChangePhoto(second).IsSuccess.Should().BeTrue();

        user.PhotoId.Should().Be(second);
        user.PhotoKey.Should().Be($"profile-photos/{user.Id:N}/{second:N}");
    }

    [Fact]
    public void BeforeTheSignUpIsComplete_ThereIsNoPhoto()
    {
        var user = SomeoneNew();

        var result = user.ChangePhoto(Guid.NewGuid());

        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        user.PhotoId.Should().BeNull();
    }

    [Fact]
    public void AnEmptyId_IsAProgrammingError()
    {
        var act = () => ASignedUpUser().ChangePhoto(Guid.Empty);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void WhoRemovesTheirOwnPhoto_IsNotWarned()
    {
        var user = ASignedUpUser();
        user.ChangePhoto(Guid.NewGuid());

        user.RemovePhoto();

        user.PhotoId.Should().BeNull();
        user.PhotoRemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public void WhenTheTeamTakesThePhotoDown_TheWarningStaysUntilANewPhoto()
    {
        var user = ASignedUpUser();
        user.ChangePhoto(Guid.NewGuid());

        user.TakeDownPhoto();
        user.PhotoId.Should().BeNull();
        user.PhotoRemovedByTeam.Should().BeTrue();

        user.RemovePhoto();
        user.PhotoRemovedByTeam.Should().BeTrue("não havia foto para tirar: o aviso continua valendo");

        user.ChangePhoto(Guid.NewGuid());
        user.PhotoRemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public void WithoutAPhoto_TheTeamHasNothingToTakeDown_AndNobodyIsWarned()
    {
        var user = ASignedUpUser();

        user.TakeDownPhoto();

        user.PhotoRemovedByTeam.Should().BeFalse();
    }
}
