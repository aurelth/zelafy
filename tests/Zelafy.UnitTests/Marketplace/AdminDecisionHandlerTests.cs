using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Aprovar e pedir ajuste pelo Admin: a decisão, quem decidiu e o aviso que nasce junto.</summary>
public class AdminDecisionHandlerTests
{
    private readonly VerificationWorld _world = new();

    [Fact]
    public async Task Approving_WhatIsInReview_ApprovesAndRecordsWhoAndWhen()
    {
        await _world.SubmitForReview();
        _world.Clock.Advance(TimeSpan.FromHours(3));

        var result = await _world.Approve();

        result.IsSuccess.Should().BeTrue();
        _world.Profile.Status.Should().Be(VerificationStatus.Approved);
        _world.Profile.ReviewedBy.Should().Be(VerificationWorld.ReviewerId);
        _world.Profile.ReviewedAt.Should().Be(_world.Clock.GetUtcNow());
        _world.Profiles.VerificationUpdated.Should().ContainSingle().Which.Should().BeSameAs(_world.Profile);
    }

    [Fact]
    public async Task Approving_CreatesExactlyOneNotice_ForThePersonOfTheProfile()
    {
        await _world.SubmitForReview();

        await _world.Approve();

        var notice = _world.Notices.Items.Should().ContainSingle().Subject;
        notice.UserId.Should().Be(VerificationWorld.UserId);
        notice.Kind.Should().Be(VerificationNoticeKind.Approved);
        notice.CreatedAt.Should().Be(_world.Clock.GetUtcNow());
        notice.IsPending.Should().BeTrue("o SMS sai depois, fora desta transação");
    }

    [Fact]
    public async Task AskingForAnAdjustment_RecordsTheReason_WhoAndWhen_AndCreatesTheNotice()
    {
        await _world.SubmitForReview();

        var result = await _world.RequestAdjustment("  A foto da frente ficou desfocada.  ");

        result.IsSuccess.Should().BeTrue();
        _world.Profile.Status.Should().Be(VerificationStatus.NeedsAdjustment);
        _world.Profile.ReviewNote.Should().Be("A foto da frente ficou desfocada.");
        _world.Profile.ReviewedBy.Should().Be(VerificationWorld.ReviewerId);
        _world.Notices.Items.Should().ContainSingle().Which.Kind.Should().Be(VerificationNoticeKind.NeedsAdjustment);
    }

    [Fact]
    public async Task TheDecision_ReadsTheProfileWithTheLock_ThenSavesTheVerification()
    {
        await _world.SubmitForReview();
        _world.Log.Calls.Clear();

        await _world.Approve();

        _world.Log.Calls.Should().Equal("find-for-update", "update-verification");
    }

    [Fact]
    public async Task APersonWithoutAProfile_IsNotFound_AndNothingIsCreated()
    {
        var result = await _world.Approve(userId: Guid.NewGuid());

        result.Error.Should().Be(MarketplaceErrors.VerificationNotFound);
        _world.Notices.Items.Should().BeEmpty();
        _world.Profiles.VerificationUpdated.Should().BeEmpty();
    }

    [Fact]
    public async Task AdjustmentOfAPersonWithoutAProfile_IsAlsoNotFound()
    {
        var result = await _world.RequestAdjustment("Motivo.", userId: Guid.NewGuid());

        result.Error.Should().Be(MarketplaceErrors.VerificationNotFound);
        _world.Notices.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(VerificationStatus.Incomplete)]
    [InlineData(VerificationStatus.Approved)]
    [InlineData(VerificationStatus.NeedsAdjustment)]
    public async Task WhatIsNotInReview_CannotBeDecided_AndNoNoticeIsCreated(VerificationStatus status)
    {
        if (status != VerificationStatus.Incomplete)
        {
            await _world.SubmitForReview();
            if (status == VerificationStatus.Approved)
            {
                await _world.Approve();
            }
            else
            {
                await _world.RequestAdjustment("Motivo.");
            }

            _world.Notices.Items.Clear();
        }

        var approve = await _world.Approve(reviewerId: Guid.NewGuid());
        var adjust = await _world.RequestAdjustment("Outro motivo.", reviewerId: Guid.NewGuid());

        approve.Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        adjust.Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        _world.Profile.Status.Should().Be(status);
        _world.Notices.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task TheSecondAdminWhoDecidesAfterTheFirst_GetsAConflict_AndNoSecondNoticeExists()
    {
        await _world.SubmitForReview();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var firstResult = await _world.Approve(reviewerId: first);
        var secondResult = await _world.RequestAdjustment("Motivo.", reviewerId: second);

        firstResult.IsSuccess.Should().BeTrue();
        secondResult.Error.Should().Be(MarketplaceErrors.VerificationNotInReview);
        _world.Profile.ReviewedBy.Should().Be(first);
        _world.Notices.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task NobodyDecidesOnTheirOwnProfile_Forbidden_AndNoNoticeIsCreated()
    {
        await _world.SubmitForReview();

        var approve = await _world.Approve(reviewerId: VerificationWorld.UserId);
        var adjust = await _world.RequestAdjustment("Motivo.", reviewerId: VerificationWorld.UserId);

        approve.Error.Should().Be(MarketplaceErrors.CannotReviewOwnProfile);
        adjust.Error.Should().Be(MarketplaceErrors.CannotReviewOwnProfile);
        _world.Profile.Status.Should().Be(VerificationStatus.InReview);
        _world.Profile.ReviewedBy.Should().BeNull();
        _world.Profiles.VerificationUpdated.Should().BeEmpty();
        _world.Notices.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnAdjustmentWithoutAReason_IsRefused_AndNothingIsSavedOrCreated(string? note)
    {
        await _world.SubmitForReview();

        var result = await _world.RequestAdjustment(note);

        result.Error.Should().Be(MarketplaceErrors.InvalidReviewNote);
        _world.Profile.Status.Should().Be(VerificationStatus.InReview);
        _world.Profiles.VerificationUpdated.Should().BeEmpty();
        _world.Notices.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AReasonOver300Characters_IsRefused()
    {
        await _world.SubmitForReview();

        var result = await _world.RequestAdjustment(new string('a', 301));

        result.Error.Should().Be(MarketplaceErrors.InvalidReviewNote);
        _world.Notices.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AReasonOfExactly300Characters_IsAccepted()
    {
        await _world.SubmitForReview();

        var result = await _world.RequestAdjustment(new string('a', 300));

        result.IsSuccess.Should().BeTrue();
        _world.Profile.ReviewNote.Should().HaveLength(300);
    }

    [Fact]
    public async Task AfterTheAdjustmentRound_ANewDecisionCreatesANewNotice()
    {
        await _world.SubmitForReview();
        await _world.RequestAdjustment("A selfie ficou escura.");
        (await _world.Submit()).IsSuccess.Should().BeTrue();

        await _world.Approve();

        _world.Notices.Items.Select(notice => notice.Kind)
            .Should().Equal(VerificationNoticeKind.NeedsAdjustment, VerificationNoticeKind.Approved);
        _world.Notices.Items.Select(notice => notice.Id).Distinct().Should().HaveCount(2);
    }
}
