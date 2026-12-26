using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>O cadastro aberto no painel do Admin: o que quem confere vê, e o que nunca vê.</summary>
public class VerificationCaseHandlerTests
{
    private static readonly Guid ReviewerCardId = VerificationWorld.ReviewerId;

    private static readonly Guid PhotoId = Guid.Parse("99999999-8888-7777-6666-555555555555");

    private readonly VerificationWorld _world = new();

    private void KnowThePeople()
    {
        _world.Directory.Cards[VerificationWorld.UserId] =
            new UserCard(VerificationWorld.UserId, "Carlos Dias Martins", "Carlos M.", "(47) 9****-3318", PhotoId);
        _world.Directory.Cards[ReviewerCardId] = new UserCard(ReviewerCardId, "Ana Beatriz Admin", "Ana A.", "(47) 9****-0001", null);
    }

    [Fact]
    public async Task AnInReviewCase_ShowsThePersonWhatTheyToldAndTheDocuments()
    {
        KnowThePeople();
        await _world.SubmitForReview();

        var result = await _world.Case();

        result.IsSuccess.Should().BeTrue();
        var view = result.Value;
        view.UserId.Should().Be(VerificationWorld.UserId);
        view.Status.Should().Be("in-review");
        view.FullName.Should().Be("Carlos Dias Martins");
        view.ShortName.Should().Be("Carlos M.");
        view.MaskedPhone.Should().Be("(47) 9****-3318");
        view.PhotoId.Should().Be(PhotoId);
        view.Services.Should().Equal("cleaning");
        view.Cities.Should().Equal("blumenau");
        view.Note.Should().BeEmpty();
        view.SubmittedAt.Should().Be(_world.Profile.SubmittedAt);
        view.ReviewedAt.Should().BeNull();
        view.ReviewedBy.Should().BeNull();
    }

    [Fact]
    public async Task TheDocuments_AreListedInTheOrderOfTheScreen_WithTheFileInfo()
    {
        KnowThePeople();
        await _world.SubmitForReview();

        var documents = (await _world.Case()).Value.Documents;

        documents.Select(document => document.Type).Should().Equal(VerificationWorld.AllFour);
        documents.Should().OnlyContain(document => document.FileName == "foto.jpg" && document.ContentType == "image/jpeg" && document.SizeBytes > 0);
    }

    [Fact]
    public async Task TheCase_NeverCarriesTheStorageKeyOrAWholePhone()
    {
        KnowThePeople();
        await _world.SubmitForReview();

        var view = (await _world.Case()).Value;

        typeof(Zelafy.Marketplace.Application.Features.GetVerificationCase.VerificationCaseDocument).GetProperties().Select(property => property.Name)
            .Should().NotContain("StorageKey");
        view.MaskedPhone.Should().Contain("****").And.NotContain("99123");
    }

    [Fact]
    public async Task ADecidedCase_ShowsWhoDecidedByShortName_AndTheReasonOfAnAdjustment()
    {
        KnowThePeople();
        await _world.SubmitForReview();
        await _world.RequestAdjustment("A foto da frente ficou desfocada.");

        var view = (await _world.Case()).Value;

        view.Status.Should().Be("needs-adjustment");
        view.Note.Should().Be("A foto da frente ficou desfocada.");
        view.ReviewedAt.Should().Be(_world.Profile.ReviewedAt);
        view.ReviewedBy.Should().Be("Ana A.");
    }

    [Fact]
    public async Task AnApprovedCase_IsStillOpenForReading()
    {
        KnowThePeople();
        await _world.SubmitForReview();
        await _world.Approve();

        var view = (await _world.Case()).Value;

        view.Status.Should().Be("approved");
        view.ReviewedBy.Should().Be("Ana A.");
        view.Documents.Should().HaveCount(4);
    }

    [Fact]
    public async Task ThePersonAndTheReviewer_AreAskedOfTheDirectoryInOneGo()
    {
        KnowThePeople();
        await _world.SubmitForReview();
        await _world.Approve();

        await _world.Case();

        _world.Directory.Asked.Should().ContainSingle().Which.Should().BeEquivalentTo([VerificationWorld.UserId, VerificationWorld.ReviewerId]);
    }

    [Fact]
    public async Task WithoutAReviewer_OnlyThePersonIsAsked()
    {
        KnowThePeople();
        await _world.SubmitForReview();

        await _world.Case();

        _world.Directory.Asked.Should().ContainSingle().Which.Should().Equal(VerificationWorld.UserId);
    }

    [Fact]
    public async Task AReviewerTheDirectoryDoesNotKnow_IsShownAsWithoutName_NotAsNobody()
    {
        await _world.SubmitForReview();
        await _world.Approve();

        var view = (await _world.Case()).Value;

        view.ReviewedBy.Should().Be("Sem nome", "alguém decidiu: dizer que ninguém decidiu seria falso");
        view.FullName.Should().Be("Sem nome");
        view.MaskedPhone.Should().BeEmpty();
    }

    [Fact]
    public async Task APersonWhoDidNotSendTheDocumentsYet_HasNoCase()
    {
        KnowThePeople();

        var result = await _world.Case();

        result.Error.Should().Be(MarketplaceErrors.VerificationNotFound);
        _world.Directory.Asked.Should().BeEmpty("nada de pessoal é consultado de quem não tem cadastro para conferir");
    }

    [Fact]
    public async Task APersonWithoutAProfile_HasNoCase()
    {
        var result = await _world.Case(userId: Guid.NewGuid());

        result.Error.Should().Be(MarketplaceErrors.VerificationNotFound);
        result.Error.Type.Should().Be(Zelafy.SharedKernel.Results.ErrorType.NotFound);
    }
}
