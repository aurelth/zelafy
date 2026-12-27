using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Quem decidiu: o registro de quem aprovou ou pediu ajuste, e a regra de que ninguém decide sobre o próprio cadastro.</summary>
public class ReviewerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    private static ProfessionalProfile InReview()
    {
        var profile = ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Now).Value;
        profile.Submit(AllFour, Now).IsSuccess.Should().BeTrue();
        return profile;
    }

    [Fact]
    public void ABrandNewProfile_HasNoReviewer()
    {
        ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Now).Value.ReviewedBy.Should().BeNull();
    }

    [Fact]
    public void WhoApproves_IsRecorded_WithTheTime()
    {
        var profile = InReview();

        profile.Approve(VerificationWorld.ReviewerId, Now.AddHours(1)).IsSuccess.Should().BeTrue();

        profile.ReviewedBy.Should().Be(VerificationWorld.ReviewerId);
        profile.ReviewedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void WhoAsksForAnAdjustment_IsRecorded_WithTheTime()
    {
        var profile = InReview();

        profile.RequestAdjustment(VerificationWorld.ReviewerId, "A selfie ficou escura.", Now.AddHours(1)).IsSuccess.Should().BeTrue();

        profile.ReviewedBy.Should().Be(VerificationWorld.ReviewerId);
        profile.ReviewedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void SubmittingAgain_ClearsWhoDecidedBefore()
    {
        var profile = InReview();
        profile.RequestAdjustment(VerificationWorld.ReviewerId, "A selfie ficou escura.", Now.AddHours(1));

        profile.Submit(AllFour, Now.AddDays(1)).IsSuccess.Should().BeTrue();

        profile.ReviewedBy.Should().BeNull("a decisão antiga já foi respondida; a próxima terá o seu responsável");
    }

    [Fact]
    public void AnotherReviewer_DecidingAfterAnAdjustmentRound_IsRecordedInsteadOfTheFirst()
    {
        var profile = InReview();
        profile.RequestAdjustment(VerificationWorld.ReviewerId, "A selfie ficou escura.", Now.AddHours(1));
        profile.Submit(AllFour, Now.AddDays(1));
        var second = Guid.NewGuid();

        profile.Approve(second, Now.AddDays(2));

        profile.ReviewedBy.Should().Be(second);
    }

    [Fact]
    public void NobodyApproves_TheirOwnProfile_EvenInReview()
    {
        var profile = InReview();

        var result = profile.Approve(UserId, Now.AddHours(1));

        result.Error.Should().Be(MarketplaceErrors.CannotReviewOwnProfile);
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.ReviewedBy.Should().BeNull();
        profile.ReviewedAt.Should().BeNull();
    }

    [Fact]
    public void NobodyAsksForAnAdjustment_OnTheirOwnProfile()
    {
        var profile = InReview();

        var result = profile.RequestAdjustment(UserId, "Motivo.", Now.AddHours(1));

        result.Error.Should().Be(MarketplaceErrors.CannotReviewOwnProfile);
        profile.Status.Should().Be(VerificationStatus.InReview);
        profile.ReviewNote.Should().BeEmpty();
        profile.ReviewedBy.Should().BeNull();
    }

    [Fact]
    public void TheOwnProfileRule_IsForbidden_NotAConflict_SoTheApiAnswers403()
    {
        MarketplaceErrors.CannotReviewOwnProfile.Type.Should().Be(Zelafy.SharedKernel.Results.ErrorType.Forbidden);
    }

    [Fact]
    public void ADecisionThatFails_RecordsNobody()
    {
        var profile = InReview();

        profile.RequestAdjustment(VerificationWorld.ReviewerId, "   ", Now.AddHours(1)).Error.Should().Be(MarketplaceErrors.InvalidReviewNote);

        profile.ReviewedBy.Should().BeNull();
        profile.Status.Should().Be(VerificationStatus.InReview);
    }

    [Fact]
    public void ADecisionOnWhatIsNotInReview_KeepsTheFirstReviewer()
    {
        var profile = InReview();
        profile.Approve(VerificationWorld.ReviewerId, Now.AddHours(1));

        var result = profile.Approve(Guid.NewGuid(), Now.AddHours(2));

        result.Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        profile.ReviewedBy.Should().Be(VerificationWorld.ReviewerId);
        profile.ReviewedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void AnEmptyReviewer_IsACallerError()
    {
        var profile = InReview();

        var approve = () => profile.Approve(Guid.Empty, Now);
        var adjust = () => profile.RequestAdjustment(Guid.Empty, "Motivo.", Now);

        approve.Should().Throw<ArgumentException>();
        adjust.Should().Throw<ArgumentException>();
        profile.Status.Should().Be(VerificationStatus.InReview);
    }
}
