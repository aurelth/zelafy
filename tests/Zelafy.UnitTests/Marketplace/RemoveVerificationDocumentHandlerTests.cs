using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class RemoveVerificationDocumentHandlerTests
{
    [Fact]
    public async Task RemovingAPhoto_TakesItOffTheVerification_AndQueuesTheFileToBeErased()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        var key = world.Documents.Items.Single(item => item.Type == "selfie").StorageKey;

        var result = await world.Remove("selfie");

        result.IsSuccess.Should().BeTrue();
        result.Value.Documents.Select(item => item.Type).Should().Equal("id-front", "id-back", "proof-of-address");
        world.Documents.Items.Should().NotContain(item => item.Type == "selfie");
        world.Discards.Pending.Should().Equal(key);

        // O arquivo só sai na limpeza que roda depois de a transação confirmar.
        world.Storage.Files.Should().ContainKey(key);
    }

    [Fact]
    public async Task RemovingWhatWasNeverSent_IsNotAnError_AndChangesNothing()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front");

        var result = await world.Remove("selfie");

        result.IsSuccess.Should().BeTrue();
        result.Value.Documents.Should().ContainSingle().Which.Type.Should().Be("id-front");
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task OnePersonNeverRemovesAnotherPersonsDocument()
    {
        var world = new VerificationWorld();
        var other = Guid.NewGuid();
        world.Profiles.Items.Add(ProfessionalProfile.Create(other, ["cleaning"], ["itajai"], null, TestCatalog.Options, world.Clock.GetUtcNow()).Value);
        await world.Upload("id-front", userId: other);

        await world.Remove("id-front");

        world.Documents.Items.Should().ContainSingle().Which.UserId.Should().Be(other);
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task TheProfileIsLocked_BeforeAnythingIsChanged()
    {
        var world = new VerificationWorld();
        await world.Upload("selfie");
        world.Log.Calls.Clear();

        await world.Remove("selfie");

        world.Log.Calls.IndexOf("find-for-update").Should().BeLessThan(world.Log.Calls.IndexOf("remove-document"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Selfie")]
    [InlineData("passport")]
    public async Task ATypeOutsideTheList_IsRefused(string? type)
    {
        var world = new VerificationWorld();

        var result = await world.Remove(type);

        result.Error.Should().Be(MarketplaceErrors.InvalidDocumentType);
        world.Log.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task SomeoneWhoHasNotFilledTheProfile_GetsNotFound()
    {
        var world = new VerificationWorld(withProfile: false);

        var result = await world.Remove("selfie");

        result.Error.Should().Be(MarketplaceErrors.ProfessionalProfileNotFound);
    }

    [Fact]
    public async Task WhileInReview_TheDocumentsAreLocked_AndNothingIsRemoved()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Profile.Submit(VerificationWorld.AllFour, world.Clock.GetUtcNow());

        var result = await world.Remove("selfie");

        result.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        world.Documents.Items.Should().HaveCount(4);
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task AfterAnAdjustmentIsRequested_ThePersonCanRemoveAPhoto()
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Profile.Submit(VerificationWorld.AllFour, world.Clock.GetUtcNow());
        world.Profile.RequestAdjustment(VerificationWorld.ReviewerId, "Refaça a selfie.", world.Clock.GetUtcNow());

        var result = await world.Remove("selfie");

        result.IsSuccess.Should().BeTrue();
        result.Value.Documents.Should().HaveCount(3);
    }
}
