using System.Text;
using FluentValidation;
using Zelafy.Identity.Application.Features.SetProfilePhoto;
using Zelafy.Identity.Domain;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity;

public class ProfilePhotoHandlersTests
{
    private readonly PhotoWorld _world = new();

    private void NothingWasStored()
    {
        _world.Storage.Files.Should().BeEmpty();
        _world.Users.PhotosUpdated.Should().BeEmpty();
        _world.Discards.Pending.Should().BeEmpty();
        _world.Person.PhotoId.Should().BeNull();
    }

    [Fact]
    public async Task TheFirstPhoto_IsStoredClean_AndTheAnswerSaysWhichItIs()
    {
        var result = await _world.Set(JpegFile.SquareWithMetadata("GPS -26.9187"));

        result.IsSuccess.Should().BeTrue();
        result.Value.PhotoId.Should().Be(_world.Person.PhotoId).And.NotBeNull();
        result.Value.PhotoRemovedByTeam.Should().BeFalse();
        result.Value.Name.Should().Be("Maria Souza");
        _world.Users.PhotosUpdated.Should().ContainSingle().Which.Should().BeSameAs(_world.Person);
        _world.Users.LockedReads.Should().Be(1, "dois envios ao mesmo tempo não podem se perder");
        var (key, bytes) = _world.Storage.Files.Should().ContainSingle().Subject;
        key.Should().Be(_world.Person.PhotoKey);
        bytes.Should().Equal(JpegFile.Square());
        Encoding.Latin1.GetString(bytes).Should().NotContain("GPS");
        _world.Storage.ContentTypes[key].Should().Be("image/jpeg");
        _world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task AnotherPhoto_GetsANewIdAndANewKey_AndTheOldFileWaitsToBeErased()
    {
        await _world.Set();
        var (oldId, oldKey) = (_world.Person.PhotoId!.Value, _world.Person.PhotoKey!);

        var result = await _world.Set(JpegFile.Square(256));

        result.Value.PhotoId.Should().NotBeNull().And.NotBe(oldId);
        _world.Discards.Pending.Should().Equal(oldKey);
        _world.Storage.Files.Keys.Should().BeEquivalentTo([oldKey, _world.Person.PhotoKey!], "o antigo só sai depois que a troca é confirmada");
    }

    [Fact]
    public async Task APhotoOverTheLimit_IsRefused_BeforeThePersonIsLocked()
    {
        var result = await _world.Set(new byte[ProfilePhotoImage.MaxBytes + 1]);

        result.Error.Should().Be(IdentityErrors.PhotoTooLarge);
        _world.Users.LockedReads.Should().Be(0);
        NothingWasStored();
    }

    [Fact]
    public async Task APhotoOfExactlyTheLimit_IsAccepted()
    {
        var square = JpegFile.Square();
        var filler = new byte[ProfilePhotoImage.MaxBytes - square.Length];

        (await _world.Set([.. square, .. filler])).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task AFileThatIsNotTheCroppedPhoto_IsRefused_BeforeThePersonIsLocked()
    {
        (await _world.Set(Photos.Png())).Error.Should().Be(IdentityErrors.PhotoFormatInvalid);
        (await _world.Set([])).Error.Should().Be(IdentityErrors.PhotoFormatInvalid);

        _world.Users.LockedReads.Should().Be(0);
        NothingWasStored();
    }

    [Fact]
    public async Task WhoHasNotFinishedTheSignUp_CannotHaveAPhoto()
    {
        var world = new PhotoWorld(signedUp: false);

        (await world.Set()).Error.Should().Be(IdentityErrors.ProfileIncomplete);

        world.Storage.Files.Should().BeEmpty();
        world.Users.PhotosUpdated.Should().BeEmpty();
    }

    [Fact]
    public async Task ATokenOfSomeoneWhoNoLongerExists_IsABadSession()
    {
        (await _world.Set(userId: Guid.NewGuid())).Error.Should().Be(IdentityErrors.SessionInvalid);
        (await _world.Remove(Guid.NewGuid())).Error.Should().Be(IdentityErrors.SessionInvalid);

        NothingWasStored();
    }

    [Fact]
    public async Task WhenTheStorageFails_NothingIsRecorded()
    {
        _world.Storage.FailOnPut = true;

        await _world.Invoking(world => world.Set()).Should().ThrowAsync<IOException>();

        _world.Users.PhotosUpdated.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WhenTheDatabaseFails_TheNewFileIsErased_AndTheErrorIsNotHidden(bool onPhoto)
    {
        await _world.Set();
        var oldKey = _world.Person.PhotoKey!;
        _world.Users.FailOnPhoto = onPhoto;
        _world.Discards.FailOnAdd = !onPhoto;

        (await _world.Invoking(world => world.Set()).Should().ThrowAsync<InvalidOperationException>()).WithMessage("banco fora do ar");

        _world.Storage.Files.Keys.Should().Equal(oldKey);
        _world.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenNotEvenTheNewFileCanBeErased_TheOriginalErrorIsTheOneThatShows_AndTheLogSaysNothingOfThePerson()
    {
        _world.Users.FailOnPhoto = true;
        _world.Storage.FailAllDeletes = true;

        await _world.Invoking(world => world.Set()).Should().ThrowAsync<InvalidOperationException>();

        LoggedOnly(4009);
    }

    [Fact]
    public async Task RemovingThePhoto_BringsTheInitialsBack_AndLeavesTheFileToBeErased()
    {
        await _world.Set();
        var key = _world.Person.PhotoKey!;

        var result = await _world.Remove();

        result.Value.PhotoId.Should().BeNull();
        result.Value.PhotoRemovedByTeam.Should().BeFalse();
        _world.Users.PhotosUpdated.Should().HaveCount(2);
        _world.Users.LockedReads.Should().Be(2);
        _world.Discards.Pending.Should().Equal(key);
        _world.Storage.Files.Should().ContainKey(key);
    }

    [Fact]
    public async Task RemovingWithoutAPhoto_ChangesNothing_AndIsNotAnError()
    {
        (await _world.Remove()).IsSuccess.Should().BeTrue();
        (await _world.TakeDown()).IsSuccess.Should().BeTrue();

        NothingWasStored();
        _world.Person.PhotoRemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public async Task WhenTheTeamTakesThePhotoDown_ThePersonIsTold_UntilTheySendAnother()
    {
        await _world.Set();
        var key = _world.Person.PhotoKey!;

        (await _world.TakeDown()).IsSuccess.Should().BeTrue();

        _world.Person.PhotoId.Should().BeNull();
        _world.Person.PhotoRemovedByTeam.Should().BeTrue();
        _world.Discards.Pending.Should().Equal(key);
        (await _world.Remove()).Value.PhotoRemovedByTeam.Should().BeTrue();
        (await _world.Set()).Value.PhotoRemovedByTeam.Should().BeFalse();
    }

    [Fact]
    public async Task TheTakeDown_IsLogged_WithoutSayingWhose()
    {
        await _world.Set();

        await _world.TakeDown();

        var entry = _world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(4011);
        entry.Message.Should().NotContain(_world.Person.Id.ToString("N")).And.NotContain(_world.Person.Id.ToString());
    }

    [Fact]
    public async Task TakingDownThePhotoOfSomeoneWhoDoesNotExist_IsNotFound()
        => (await _world.TakeDown(Guid.NewGuid())).Error.Should().Be(IdentityErrors.UserNotFound);

    [Fact]
    public async Task ThePhoto_IsOpenedAsAJpeg()
    {
        await _world.Set();

        var photo = (await _world.Open()).Value;

        photo.ContentType.Should().Be("image/jpeg");
        using var copy = new MemoryStream();
        await using (photo.Content)
        {
            await photo.Content.CopyToAsync(copy);
        }

        copy.ToArray().Should().Equal(JpegFile.Square());
    }

    [Fact]
    public async Task WithoutAPhoto_OrWithoutAPerson_ThereIsNothingToOpen_AndNothingToLog()
    {
        (await _world.Open()).Error.Should().Be(IdentityErrors.PhotoUnavailable);
        (await _world.Open(Guid.NewGuid())).Error.Should().Be(IdentityErrors.PhotoUnavailable);

        _world.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenTheFileIsGoneFromTheStorage_ItIsNotFound_AndTheTeamCanSeeItInTheLog()
    {
        await _world.Set();
        _world.Storage.Files.Clear();

        (await _world.Open()).Error.Should().Be(IdentityErrors.PhotoUnavailable);

        LoggedOnly(4010, withException: false);
    }

    [Fact]
    public async Task ThePurge_ErasesTheReplacedFiles_AndAFileThatFailsWaitsForTheNext()
    {
        await _world.Set();
        var first = _world.Person.PhotoKey!;
        await _world.Set();
        var second = _world.Person.PhotoKey!;
        await _world.Set();
        _world.Storage.FailOnDelete.Add(first);

        (await _world.Purge()).Value.Should().Be(1);

        _world.Discards.Pending.Should().Equal(first);
        _world.Storage.Files.Keys.Should().BeEquivalentTo([first, _world.Person.PhotoKey!]).And.NotContain(second);
        LoggedOnly(4008);
        _world.Storage.FailOnDelete.Clear();
        (await _world.Purge()).Value.Should().Be(1);
        _world.Storage.Files.Keys.Should().Equal(_world.Person.PhotoKey!);
    }

    [Fact]
    public async Task ACommandWithoutAFile_IsRefusedAsNotAPhoto()
    {
        var validator = (IValidator<SetProfilePhotoCommand>)new SetProfilePhotoValidator();

        var refused = await validator.ValidateAsync(new SetProfilePhotoCommand(Guid.NewGuid(), null!));

        refused.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be(IdentityErrors.PhotoFormatInvalid.Code);
        (await validator.ValidateAsync(new SetProfilePhotoCommand(Guid.NewGuid(), Stream.Null))).IsValid.Should().BeTrue();
    }

    private void LoggedOnly(int eventId, bool withException = true)
    {
        var entry = _world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(eventId);
        entry.Exception.Should().BeNull("só o tipo dela vai para o log");
        entry.Message.Should().NotContain("profile-photos/").And.NotContain(_world.Person.Id.ToString("N"));
        if (withException)
        {
            entry.Properties["ExceptionType"].Should().Be(nameof(IOException));
        }
    }
}
