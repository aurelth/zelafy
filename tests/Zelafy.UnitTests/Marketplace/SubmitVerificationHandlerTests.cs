using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class SubmitVerificationHandlerTests
{
    [Fact]
    public async Task WithTheFourDocuments_ThePersonSubmitsForReview()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Clock.Advance(TimeSpan.FromMinutes(3));

        var result = await world.Submit();

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("in-review");
        result.Value.Note.Should().BeEmpty();
        result.Value.Documents.Select(item => item.Type).Should().Equal(VerificationWorld.AllFour);
        world.Profile.Status.Should().Be(VerificationStatus.InReview);
        world.Profile.SubmittedAt.Should().Be(world.Clock.GetUtcNow());
        world.Profiles.VerificationUpdated.Should().ContainSingle().Which.Should().BeSameAs(world.Profile);
    }

    [Fact]
    public async Task TheProfileIsLocked_BeforeTheDocumentsAreCounted()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Log.Calls.Clear();

        await world.Submit();

        world.Log.Calls.IndexOf("find-for-update").Should().BeLessThan(world.Log.Calls.IndexOf("list-documents"));
    }

    [Fact]
    public async Task WithADocumentMissing_NothingIsSubmitted()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front");
        await world.Upload("id-back");
        await world.Upload("selfie");

        var result = await world.Submit();

        result.Error.Should().Be(MarketplaceErrors.DocumentsMissing);
        world.Profile.Status.Should().Be(VerificationStatus.Incomplete);
        world.Profiles.VerificationUpdated.Should().BeEmpty();
    }

    [Fact]
    public async Task AfterSubmitting_ThePersonCannotSubmitAgain_NorChangeDocuments()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        await world.Submit();

        var again = await world.Submit();
        var upload = await world.Upload("selfie");
        var remove = await world.Remove("selfie");

        again.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        upload.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        remove.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        world.Profiles.VerificationUpdated.Should().ContainSingle();
    }

    [Fact]
    public async Task AfterAnAdjustmentIsRequested_ThePersonCanFixAPhotoAndSubmitAgain()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        await world.Submit();
        world.Profile.RequestAdjustment(VerificationWorld.ReviewerId, "A frente ficou desfocada.", world.Clock.GetUtcNow());
        world.Clock.Advance(TimeSpan.FromHours(2));
        await world.Upload("id-front");

        var result = await world.Submit();

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("in-review");
        result.Value.Note.Should().BeEmpty();
        world.Profile.SubmittedAt.Should().Be(world.Clock.GetUtcNow());
    }

    [Fact]
    public async Task OnePersonNeverSubmitsWithAnotherPersonsDocuments()
    {
        var world = new VerificationWorld();
        var other = Guid.NewGuid();
        world.Profiles.Items.Add(ProfessionalProfile.Create(other, ["cleaning"], ["itajai"], null, TestCatalog.Options, world.Clock.GetUtcNow()).Value);
        foreach (var type in VerificationWorld.AllFour)
        {
            await world.Upload(type, userId: other);
        }

        var result = await world.Submit();

        result.Error.Should().Be(MarketplaceErrors.DocumentsMissing);
    }

    [Fact]
    public async Task SomeoneWhoHasNotFilledTheProfile_GetsNotFound()
    {
        var world = new VerificationWorld(withProfile: false);

        var result = await world.Submit();

        result.Error.Should().Be(MarketplaceErrors.ProfessionalProfileNotFound);
    }
}
