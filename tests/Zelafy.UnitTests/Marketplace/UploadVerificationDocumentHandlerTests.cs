using Zelafy.Marketplace.Domain;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Marketplace;

public class UploadVerificationDocumentHandlerTests
{
    [Fact]
    public async Task TheFirstPhoto_IsStoredAndShownInTheVerification()
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-front", Photos.Jpeg(2048), "rg-frente.jpg");

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("incomplete");
        var shown = result.Value.Documents.Should().ContainSingle().Subject;
        shown.Type.Should().Be("id-front");
        shown.FileName.Should().Be("rg-frente.jpg");
        shown.SizeBytes.Should().Be(2048);
        shown.UploadedAt.Should().Be(world.Clock.GetUtcNow());

        var row = world.Documents.Items.Should().ContainSingle().Subject;
        row.UserId.Should().Be(VerificationWorld.UserId);
        row.ContentType.Should().Be("image/jpeg");
        world.Storage.Files.Should().ContainKey(row.StorageKey);
        world.Storage.Files[row.StorageKey].Should().HaveCount(2048);
        world.Storage.ContentTypes[row.StorageKey].Should().Be("image/jpeg");
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task TheTypeOfThePhoto_ComesFromItsBytes_NotFromItsName()
    {
        var world = new VerificationWorld();

        await world.Upload("selfie", Photos.Png(), "selfie.jpg");

        world.Documents.Items.Should().ContainSingle().Which.ContentType.Should().Be("image/png");
    }

    [Fact]
    public async Task TheKeyIsMadeBySystem_AndNeverUsesTheNameThePersonGave()
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-back", Photos.Jpeg(), @"..\..\etc/passwd");

        var key = world.Documents.Items.Should().ContainSingle().Subject.StorageKey;
        key.Should().StartWith($"verification/{VerificationWorld.UserId:N}/id-back/");
        key.Should().NotContain("passwd").And.NotContain("..");
        result.Value.Documents.Should().ContainSingle().Which.FileName.Should().Be("passwd");
    }

    [Fact]
    public async Task SendingAgain_ReplacesThePhoto_AndLeavesTheOldFileToBeErased()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front", Photos.Jpeg(100), "antiga.jpg");
        var oldKey = world.Documents.Items.Single().StorageKey;
        world.Clock.Advance(TimeSpan.FromMinutes(5));

        var result = await world.Upload("id-front", Photos.Png(300), "nova.png");

        result.IsSuccess.Should().BeTrue();
        var row = world.Documents.Items.Should().ContainSingle().Subject;
        row.StorageKey.Should().NotBe(oldKey);
        row.ContentType.Should().Be("image/png");
        row.SizeBytes.Should().Be(300);
        row.FileName.Should().Be("nova.png");
        row.UploadedAt.Should().Be(world.Clock.GetUtcNow());
        result.Value.Documents.Should().ContainSingle().Which.FileName.Should().Be("nova.png");

        // O arquivo antigo só sai depois da transação confirmar (limpeza), nunca antes: se ela fosse desfeita,
        // o documento continuaria apontando para ele.
        world.Discards.Pending.Should().Equal(oldKey);
        world.Storage.Files.Should().ContainKey(oldKey).And.ContainKey(row.StorageKey);
    }

    [Fact]
    public async Task TheProfileIsLocked_BeforeAnythingIsWritten()
    {
        var world = new VerificationWorld();

        await world.Upload("selfie");

        var calls = world.Log.Calls;
        calls.Should().Contain("find-for-update");
        calls.IndexOf("find-for-update").Should().BeLessThan(calls.IndexOf("add-document"));
        calls.Should().NotContain("find");
    }

    [Fact]
    public async Task EachTypeIsKeptSeparately_AndOnePersonNeverTouchesAnotherPersonsDocuments()
    {
        var world = new VerificationWorld();
        var other = Guid.NewGuid();
        world.Profiles.Items.Add(ProfessionalProfile.Create(other, ["cleaning"], ["itajai"], null, TestCatalog.Options, world.Clock.GetUtcNow()).Value);
        await world.Upload("id-front", userId: other);

        var result = await world.Upload("id-front");

        world.Documents.Items.Should().HaveCount(2);
        world.Documents.Items.Select(item => item.UserId).Should().BeEquivalentTo([VerificationWorld.UserId, other]);
        result.Value.Documents.Should().ContainSingle();
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task TheDocumentsAreShownInTheOrderOfTheScreen()
    {
        var world = new VerificationWorld();
        foreach (var type in new[] { "proof-of-address", "selfie", "id-back", "id-front" })
        {
            await world.Upload(type);
        }

        var result = await world.Upload("selfie");

        result.Value.Documents.Select(item => item.Type).Should().Equal(VerificationWorld.AllFour);
    }

    [Fact]
    public async Task APhotoOfExactlyTheLimit_IsAccepted()
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-front", Photos.Jpeg((int)DocumentImage.MaxBytes));

        result.IsSuccess.Should().BeTrue();
        world.Documents.Items.Single().SizeBytes.Should().Be(DocumentImage.MaxBytes);
    }

    [Fact]
    public async Task APhotoOneByteOverTheLimit_IsRefused_AndNothingIsStored()
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-front", Photos.Jpeg((int)DocumentImage.MaxBytes + 1));

        result.Error.Should().Be(MarketplaceErrors.DocumentTooLarge);
        AssertNothingWasStored(world);
    }

    [Fact]
    public async Task AHugeStreamOfUnknownSize_IsCutAtTheLimit_WithoutBeingReadToTheEnd()
    {
        var world = new VerificationWorld();
        using var huge = new UnseekableStream(Photos.Jpeg((int)DocumentImage.MaxBytes + 5 * 1024 * 1024));

        var result = await world.Upload("id-front", content: huge);

        result.Error.Should().Be(MarketplaceErrors.DocumentTooLarge);
        huge.BytesRead.Should().BeLessThanOrEqualTo(DocumentImage.MaxBytes + 1);
        AssertNothingWasStored(world);
    }

    [Fact]
    public async Task AnEmptyFile_IsNotAPhoto()
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-front", []);

        result.Error.Should().Be(MarketplaceErrors.DocumentFormatInvalid);
        AssertNothingWasStored(world);
    }

    [Theory]
    [InlineData("%PDF-1.7 not a photo")]
    [InlineData("GIF89a......")]
    [InlineData("<html></html>")]
    [InlineData("\u0089PNG")]
    public async Task AFileThatIsNotJpegOrPng_IsRefused_WhateverItsNameSays(string text)
    {
        var world = new VerificationWorld();

        var result = await world.Upload("id-front", System.Text.Encoding.Latin1.GetBytes(text), "foto.jpg");

        result.Error.Should().Be(MarketplaceErrors.DocumentFormatInvalid);
        AssertNothingWasStored(world);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ID-FRONT")]
    [InlineData(" id-front")]
    [InlineData("passport")]
    public async Task ATypeOutsideTheList_IsRefused_BeforeAnythingHappens(string? type)
    {
        var world = new VerificationWorld();

        var result = await world.Upload(type);

        result.Error.Should().Be(MarketplaceErrors.InvalidDocumentType);
        world.Log.Calls.Should().BeEmpty();
        world.Storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task SomeoneWhoHasNotFilledTheProfile_GetsNotFound_AndNothingIsStored()
    {
        var world = new VerificationWorld(withProfile: false);

        var result = await world.Upload("id-front");

        result.Error.Should().Be(MarketplaceErrors.ProfessionalProfileNotFound);
        AssertNothingWasStored(world);
    }

    [Theory]
    [InlineData("in-review")]
    [InlineData("approved")]
    public async Task WhileInReviewOrApproved_TheDocumentsAreLocked(string state)
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Profile.Submit(VerificationWorld.AllFour, world.Clock.GetUtcNow()).IsSuccess.Should().BeTrue();
        if (state == "approved")
        {
            world.Profile.Approve(VerificationWorld.ReviewerId, world.Clock.GetUtcNow()).IsSuccess.Should().BeTrue();
        }

        var before = world.Storage.Files.Count;

        var result = await world.Upload("selfie");

        result.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        world.Storage.Files.Should().HaveCount(before);
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task AfterAnAdjustmentIsRequested_ThePersonCanSendAgain()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Profile.Submit(VerificationWorld.AllFour, world.Clock.GetUtcNow());
        world.Profile.RequestAdjustment(VerificationWorld.ReviewerId, "A selfie ficou escura.", world.Clock.GetUtcNow());

        var result = await world.Upload("selfie");

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("needs-adjustment");
        result.Value.Note.Should().Be("A selfie ficou escura.");
    }

    [Fact]
    public async Task IfTheStorageFails_NothingIsRecorded_AndTheErrorIsNotHidden()
    {
        var world = new VerificationWorld();
        world.Storage.FailOnPut = true;

        var act = () => world.Upload("id-front");

        await act.Should().ThrowAsync<IOException>();
        world.Documents.Items.Should().BeEmpty();
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task IfTheDatabaseFailsAfterTheFileIsStored_TheNewFileIsErased_AndTheErrorIsNotHidden()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front");
        var oldKey = world.Documents.Items.Single().StorageKey;
        world.Documents.FailOnWrite = new InvalidOperationException("banco fora do ar");

        var act = () => world.Upload("id-front");

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("banco fora do ar");
        world.Storage.Files.Keys.Should().Equal(oldKey);
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task IfTheNewFileCannotBeErasedEither_TheOriginalErrorStillComesOut_AndTheLogHoldsNoPersonalData()
    {
        var world = new VerificationWorld();
        world.Documents.FailOnWrite = new InvalidOperationException("banco fora do ar");
        world.Storage.FailAllDeletes = true;

        var act = () => world.Upload("id-front", fileName: "rg-do-fulano.jpg");

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("banco fora do ar");
        var entry = world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5002);
        entry.Exception.Should().BeNull();
        entry.Properties["ExceptionType"].Should().Be(nameof(IOException));
        entry.Message.Should().NotContain("rg-do-fulano").And.NotContain("verification/").And.NotContain(VerificationWorld.UserId.ToString("N"));
    }

    private static void AssertNothingWasStored(VerificationWorld world)
    {
        world.Storage.Files.Should().BeEmpty();
        world.Documents.Items.Should().BeEmpty();
        world.Discards.Pending.Should().BeEmpty();
    }
}
