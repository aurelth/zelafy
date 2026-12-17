using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Domain;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>A foto de um documento aberta pelo Admin.</summary>
public class VerificationDocumentHandlerTests
{
    private readonly VerificationWorld _world = new();

    private static async Task<byte[]> Read(Stream stream)
    {
        await using (stream)
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            return copy.ToArray();
        }
    }

    [Fact]
    public async Task TheAdmin_GetsTheSameBytesThePersonSent_WithTheRealContentType()
    {
        var photo = Photos.Png();
        (await _world.Upload("id-front", photo)).IsSuccess.Should().BeTrue();
        (await _world.Upload("id-back")).IsSuccess.Should().BeTrue();
        (await _world.Upload("selfie")).IsSuccess.Should().BeTrue();
        (await _world.Upload("proof-of-address")).IsSuccess.Should().BeTrue();
        (await _world.Submit()).IsSuccess.Should().BeTrue();

        var result = await _world.OpenDocument("id-front");

        result.IsSuccess.Should().BeTrue();
        result.Value.ContentType.Should().Be("image/png");
        (await Read(result.Value.Content)).Should().Equal(photo);
    }

    [Fact]
    public async Task EachDocument_OpensItsOwnPhoto()
    {
        await _world.UploadAll();
        await _world.Submit();

        foreach (var type in VerificationWorld.AllFour)
        {
            var result = await _world.OpenDocument(type);
            result.IsSuccess.Should().BeTrue(type);
            (await Read(result.Value.Content)).Should().NotBeEmpty();
        }
    }

    [Fact]
    public async Task ADocumentOfAnApprovedCase_StillOpensForTheAdmin()
    {
        await _world.SubmitForReview();
        await _world.Approve();

        (await _world.OpenDocument("selfie")).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ACaseThatNeverWentToReview_HasNoPhotosForTheAdmin_EvenWithPhotosUploaded()
    {
        await _world.UploadAll();

        var result = await _world.OpenDocument("selfie");

        result.Error.Should().Be(MarketplaceErrors.VerificationNotFound, "quem ainda não mandou para análise não é de quem confere");
    }

    [Fact]
    public async Task APersonWithoutAProfile_IsNotFound()
    {
        (await _world.OpenDocument("selfie", userId: Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.VerificationNotFound);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("passport")]
    [InlineData("../id-front")]
    [InlineData("ID-FRONT")]
    public async Task ATypeThatIsNotOneOfTheFour_IsRefused_AndNothingIsOpened(string? type)
    {
        await _world.SubmitForReview();

        var result = await _world.OpenDocument(type);

        result.Error.Should().Be(MarketplaceErrors.InvalidDocumentType);
        _world.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task ADocumentThePersonRemovedAfterAnAdjustment_IsUnavailable()
    {
        await _world.SubmitForReview();
        await _world.RequestAdjustment("A selfie ficou escura.");
        (await _world.Remove("selfie")).IsSuccess.Should().BeTrue();

        var result = await _world.OpenDocument("selfie");

        result.Error.Should().Be(MarketplaceErrors.DocumentUnavailable);
    }

    [Fact]
    public async Task WhenTheRowExistsButTheFileIsGone_TheAnswerIsUnavailable_AndTheLogGetsAnError()
    {
        await _world.SubmitForReview();
        _world.Storage.Files.Clear();

        var result = await _world.OpenDocument("id-back");

        result.Error.Should().Be(MarketplaceErrors.DocumentUnavailable);
        var entry = _world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5004);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["DocumentType"].Should().Be("id-back");
    }

    [Fact]
    public async Task OpeningAPhoto_IsLoggedWithTheTypeOnly_NeverThePersonTheNameOrTheKey()
    {
        await _world.SubmitForReview();
        var key = _world.Documents.Items.Single(document => document.Type == "selfie").StorageKey;
        (await _world.OpenDocument("selfie")).Value.Content.Dispose();

        var entry = _world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5003);
        entry.Level.Should().Be(LogLevel.Information);
        entry.Properties["DocumentType"].Should().Be("selfie");
        var everything = entry.Message + " " + string.Join(' ', entry.Properties.Values);
        everything.Should().NotContain(VerificationWorld.UserId.ToString()).And.NotContain(key).And.NotContain("foto.jpg");
    }

    [Fact]
    public async Task AStorageError_IsNotHidden()
    {
        await _world.SubmitForReview();
        _world.Storage.FailOnOpen = true;

        var act = () => _world.OpenDocument("selfie");

        await act.Should().ThrowAsync<IOException>();
    }
}
