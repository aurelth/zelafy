using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class VerificationStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    private static ProfessionalProfile AProfile()
        => ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Now).Value;

    private static ProfessionalProfile InReview()
    {
        var profile = AProfile();
        profile.Submit(AllFour, Now).IsSuccess.Should().BeTrue();
        return profile;
    }

    private static ProfessionalProfile NeedingAdjustment()
    {
        var profile = InReview();
        profile.RequestAdjustment(VerificationWorld.ReviewerId, "A foto da frente ficou desfocada.", Now.AddHours(1)).IsSuccess.Should().BeTrue();
        return profile;
    }

    private static ProfessionalProfile Approved()
    {
        var profile = InReview();
        profile.Approve(VerificationWorld.ReviewerId, Now.AddHours(1)).IsSuccess.Should().BeTrue();
        return profile;
    }

    [Fact]
    public void ANewProfile_StartsWithMissingDocuments_AndNothingSubmittedOrReviewed()
    {
        var profile = AProfile();

        profile.Status.Should().Be(VerificationStatus.Incomplete);
        profile.ReviewNote.Should().BeEmpty();
        profile.SubmittedAt.Should().BeNull();
        profile.ReviewedAt.Should().BeNull();
        profile.AcceptsDocumentChanges.Should().BeTrue();
    }

    [Fact]
    public void WithAllFourDocuments_ThePersonSubmitsForReview()
    {
        var profile = AProfile();

        var result = profile.Submit(AllFour, Now.AddMinutes(3));

        result.IsSuccess.Should().BeTrue();
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.SubmittedAt.Should().Be(Now.AddMinutes(3));
        profile.ReviewedAt.Should().BeNull();
        profile.AcceptsDocumentChanges.Should().BeFalse();
    }

    [Theory]
    [InlineData("id-front")]
    [InlineData("id-back")]
    [InlineData("selfie")]
    [InlineData("proof-of-address")]
    public void WithoutAnyOneOfTheFour_NothingIsSubmitted(string missing)
    {
        var profile = AProfile();

        var result = profile.Submit([.. AllFour.Where(type => type != missing)], Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.DocumentsMissing);
        profile.Status.Should().Be(VerificationStatus.Incomplete);
        profile.SubmittedAt.Should().BeNull();
    }

    [Fact]
    public void WithNoDocuments_NothingIsSubmitted()
    {
        AProfile().Submit([], Now).Error.Should().Be(MarketplaceErrors.DocumentsMissing);
    }

    [Fact]
    public void ExtraOrRepeatedCodes_DoNotReplaceAMissingDocument()
    {
        var result = AProfile().Submit(["id-front", "id-front", "id-back", "selfie", "passport"], Now);

        result.Error.Should().Be(MarketplaceErrors.DocumentsMissing);
    }

    [Fact]
    public void WhileInReview_ThePersonCannotSubmitAgainNorChangeDocuments()
    {
        var profile = InReview();
        var submittedAt = profile.SubmittedAt;

        var result = profile.Submit(AllFour, Now.AddDays(1));

        result.Error.Should().Be(MarketplaceErrors.VerificationLocked);
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.SubmittedAt.Should().Be(submittedAt);
        profile.AcceptsDocumentChanges.Should().BeFalse();
    }

    [Fact]
    public void OnceApproved_TheDocumentsAreLocked()
    {
        var profile = Approved();

        profile.Submit(AllFour, Now.AddDays(1)).Error.Should().Be(MarketplaceErrors.VerificationLocked);
        profile.Status.Should().Be(VerificationStatus.Approved);
        profile.AcceptsDocumentChanges.Should().BeFalse();
    }

    [Fact]
    public void TheTeamApproves_WhatIsInReview()
    {
        var profile = InReview();

        var result = profile.Approve(VerificationWorld.ReviewerId, Now.AddHours(2));

        result.IsSuccess.Should().BeTrue();
        profile.Status.Should().Be(VerificationStatus.Approved);
        profile.ReviewedAt.Should().Be(Now.AddHours(2));
        profile.ReviewNote.Should().BeEmpty();
    }

    [Fact]
    public void TheTeamAsksForAnAdjustment_WithTheReason_AndThePersonCanChangeDocumentsAgain()
    {
        var profile = InReview();

        var result = profile.RequestAdjustment(VerificationWorld.ReviewerId, "  A foto da frente ficou desfocada.  ", Now.AddHours(2));

        result.IsSuccess.Should().BeTrue();
        profile.Status.Should().Be(VerificationStatus.NeedsAdjustment);
        profile.ReviewNote.Should().Be("A foto da frente ficou desfocada.");
        profile.ReviewedAt.Should().Be(Now.AddHours(2));
        profile.AcceptsDocumentChanges.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void AnAdjustmentWithoutAReason_IsRefused_AndNothingChanges(string? note)
    {
        var profile = InReview();

        var result = profile.RequestAdjustment(VerificationWorld.ReviewerId, note, Now.AddHours(2));

        result.Error.Should().Be(MarketplaceErrors.InvalidReviewNote);
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.ReviewNote.Should().BeEmpty();
        profile.ReviewedAt.Should().BeNull();
    }

    [Fact]
    public void ThePersonAnswersTheAdjustment_BySubmittingAgain_AndTheOldReasonGoes()
    {
        var profile = NeedingAdjustment();

        var result = profile.Submit(AllFour, Now.AddDays(1));

        result.IsSuccess.Should().BeTrue();
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.ReviewNote.Should().BeEmpty();
        profile.ReviewedAt.Should().BeNull();
        profile.SubmittedAt.Should().Be(Now.AddDays(1));
    }

    [Fact]
    public void AfterAnAdjustment_TheFourDocumentsAreStillRequired()
    {
        var profile = NeedingAdjustment();

        var result = profile.Submit(["id-back", "selfie", "proof-of-address"], Now.AddDays(1));

        result.Error.Should().Be(MarketplaceErrors.DocumentsMissing);
        profile.Status.Should().Be(VerificationStatus.NeedsAdjustment);
        profile.ReviewNote.Should().Be("A foto da frente ficou desfocada.");
    }

    [Theory]
    [InlineData(VerificationStatus.Incomplete)]
    [InlineData(VerificationStatus.Approved)]
    [InlineData(VerificationStatus.NeedsAdjustment)]
    public void TheTeamDecides_OnlyWhatIsInReview(VerificationStatus status)
    {
        var profile = status switch
        {
            VerificationStatus.Approved => Approved(),
            VerificationStatus.NeedsAdjustment => NeedingAdjustment(),
            _ => AProfile(),
        };

        profile.Approve(VerificationWorld.ReviewerId, Now.AddDays(2)).Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        profile.RequestAdjustment(VerificationWorld.ReviewerId, "Motivo.", Now.AddDays(2)).Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        profile.Status.Should().Be(status);
    }

    [Fact]
    public void ChangingTheProfileContent_DoesNotTouchTheVerification()
    {
        var profile = Approved();

        profile.Replace(["painting"], ["itajai"], "Pinto.", TestCatalog.Options, Now.AddDays(3)).IsSuccess.Should().BeTrue();

        profile.Status.Should().Be(VerificationStatus.Approved);
        profile.ReviewedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void TheCodesOfTheEnum_AreInTheOrderOfTheJourney()
    {
        // O banco guarda o nome do estado em texto: mudar um nome exige migrar os dados.
        Enum.GetNames<VerificationStatus>().Should().Equal("Incomplete", "InReview", "Approved", "NeedsAdjustment");
    }
}
