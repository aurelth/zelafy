using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class VerificationNoticeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static VerificationNotice ANotice(VerificationNoticeKind kind = VerificationNoticeKind.Approved)
        => VerificationNotice.Create(UserId, kind, Now);

    [Theory]
    [InlineData(VerificationNoticeKind.Approved)]
    [InlineData(VerificationNoticeKind.NeedsAdjustment)]
    public void ANewNotice_IsPending_WithoutAttempts(VerificationNoticeKind kind)
    {
        var notice = ANotice(kind);

        notice.UserId.Should().Be(UserId);
        notice.Kind.Should().Be(kind);
        notice.CreatedAt.Should().Be(Now);
        notice.Id.Should().NotBe(Guid.Empty);
        notice.Attempts.Should().Be(0);
        notice.LastAttemptAt.Should().BeNull();
        notice.SentAt.Should().BeNull();
        notice.GaveUpAt.Should().BeNull();
        notice.IsPending.Should().BeTrue();
        notice.IsOutOfAttempts.Should().BeFalse();
    }

    [Fact]
    public void TwoNotices_NeverShareAnId()
    {
        ANotice().Id.Should().NotBe(ANotice().Id);
    }

    [Fact]
    public void ANoticeWithoutAPerson_IsACallerError()
    {
        var act = () => VerificationNotice.Create(Guid.Empty, VerificationNoticeKind.Approved, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ANoticeWithoutAttempts_IsDueRightAway()
    {
        ANotice().IsDue(Now).Should().BeTrue();
    }

    [Fact]
    public void AfterTheFirstFailure_TheNoticeWaitsOneMinute()
    {
        var notice = ANotice();
        notice.StartAttempt(Now);

        notice.IsDue(Now).Should().BeFalse();
        notice.IsDue(Now.AddSeconds(59)).Should().BeFalse();
        notice.IsDue(Now.AddMinutes(1)).Should().BeTrue("a espera conta a partir da última tentativa");
    }

    [Fact]
    public void AfterTheSecondFailure_TheNoticeWaitsFiveMinutes()
    {
        var notice = ANotice();
        notice.StartAttempt(Now);
        notice.StartAttempt(Now.AddMinutes(1));

        notice.IsDue(Now.AddMinutes(5)).Should().BeFalse();
        notice.IsDue(Now.AddMinutes(6).AddSeconds(-1)).Should().BeFalse();
        notice.IsDue(Now.AddMinutes(6)).Should().BeTrue();
    }

    [Fact]
    public void TheRetryDelays_AreOneThenFiveMinutes()
    {
        VerificationNotice.RetryDelayAfter(1).Should().Be(TimeSpan.FromMinutes(1));
        VerificationNotice.RetryDelayAfter(2).Should().Be(TimeSpan.FromMinutes(5));
        VerificationNotice.RetryDelayAfter(3).Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void ThereAreThreeAttempts_AndTheFourthIsRefused()
    {
        var notice = ANotice();

        notice.StartAttempt(Now);
        notice.StartAttempt(Now.AddMinutes(1));
        notice.IsOutOfAttempts.Should().BeFalse();
        notice.StartAttempt(Now.AddMinutes(6));

        notice.Attempts.Should().Be(3);
        notice.IsOutOfAttempts.Should().BeTrue();
        notice.LastAttemptAt.Should().Be(Now.AddMinutes(6));
        var fourth = () => notice.StartAttempt(Now.AddMinutes(20));
        fourth.Should().Throw<InvalidOperationException>();
        notice.Attempts.Should().Be(3);
    }

    [Fact]
    public void ANoticeThatRanOutOfAttempts_IsStillDueOnce_SoItCanBeClosed()
    {
        var notice = ANotice();
        notice.StartAttempt(Now);
        notice.StartAttempt(Now.AddMinutes(1));
        notice.StartAttempt(Now.AddMinutes(6));

        notice.IsDue(Now.AddMinutes(7)).Should().BeFalse();
        notice.IsDue(Now.AddMinutes(11)).Should().BeTrue("uma queda no meio da última tentativa não pode deixá-lo pendente para sempre");
    }

    [Fact]
    public void ASentNotice_IsNoLongerPendingNorDue()
    {
        var notice = ANotice();
        notice.StartAttempt(Now);

        notice.MarkSent(Now.AddSeconds(2));

        notice.SentAt.Should().Be(Now.AddSeconds(2));
        notice.IsPending.Should().BeFalse();
        notice.IsDue(Now.AddDays(1)).Should().BeFalse();
    }

    [Fact]
    public void ANoticeGivenUpOn_IsNoLongerPendingNorDue()
    {
        var notice = ANotice();

        notice.GiveUp(Now.AddMinutes(30));

        notice.GaveUpAt.Should().Be(Now.AddMinutes(30));
        notice.SentAt.Should().BeNull();
        notice.IsPending.Should().BeFalse();
        notice.IsDue(Now.AddDays(1)).Should().BeFalse();
    }

    [Fact]
    public void AnEndedNotice_CannotBeEndedAgainOrAttemptedAgain()
    {
        var sent = ANotice();
        sent.MarkSent(Now);
        var gaveUp = ANotice();
        gaveUp.GiveUp(Now);

        var sentAgain = () => sent.MarkSent(Now.AddMinutes(1));
        var giveUpAfterSent = () => sent.GiveUp(Now.AddMinutes(1));
        var sendAfterGiveUp = () => gaveUp.MarkSent(Now.AddMinutes(1));
        var attemptAfterGiveUp = () => gaveUp.StartAttempt(Now.AddMinutes(1));

        sentAgain.Should().Throw<InvalidOperationException>();
        giveUpAfterSent.Should().Throw<InvalidOperationException>();
        sendAfterGiveUp.Should().Throw<InvalidOperationException>();
        attemptAfterGiveUp.Should().Throw<InvalidOperationException>();
        sent.GaveUpAt.Should().BeNull();
        gaveUp.SentAt.Should().BeNull();
    }
}
