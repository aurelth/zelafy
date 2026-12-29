using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>O envio dos SMS das decisões: o texto de cada um, o reenvio, a desistência e o que nunca se manda.</summary>
public class NoticeDispatcherTests
{
    private static readonly Result Failed = Result.Failure(Error.Failure("identity.text.send_failed", "Falhou."));

    private readonly VerificationWorld _world = new();

    private Notice OnlyNotice => _world.Notices.Items.Single();

    [Fact]
    public async Task AnApproval_SendsTheApprovedText_ToThePerson_AndMarksTheNoticeAsSent()
    {
        await _world.SubmitForReview();
        await _world.Approve();

        var sent = await _world.Dispatch();

        sent.Should().Be(1);
        _world.Messages.Sent.Should().ContainSingle().Which.Should().Be((VerificationWorld.UserId, NoticeTexts.Approved));
        OnlyNotice.SentAt.Should().Be(_world.Clock.GetUtcNow());
        OnlyNotice.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task AnAdjustment_SendsTheAdjustmentText_WithoutTheReason()
    {
        await _world.SubmitForReview();
        await _world.RequestAdjustment("A foto da frente ficou desfocada.");

        await _world.Dispatch();

        var (_, text) = _world.Messages.Sent.Should().ContainSingle().Subject;
        text.Should().Be(NoticeTexts.NeedsAdjustment);
        text.Should().NotContain("desfocada", "o SMS aparece na tela bloqueada: o motivo a pessoa lê dentro do Zelafy");
    }

    [Fact]
    public async Task ANoticeThatWasSent_IsNeverSentAgain()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        await _world.Dispatch();

        _world.Clock.Advance(TimeSpan.FromHours(1));
        var again = await _world.Dispatch();

        again.Should().Be(0);
        _world.Messages.Sent.Should().HaveCount(1);
    }

    [Fact]
    public async Task WithNothingPending_NothingIsSent()
    {
        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().BeEmpty();
        _world.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task AFailedSend_IsRetriedAfterOneMinute_NotBefore()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Script(Failed);

        (await _world.Dispatch()).Should().Be(0);
        _world.Clock.Advance(TimeSpan.FromSeconds(59));
        (await _world.Dispatch()).Should().Be(0);
        _world.Messages.Sent.Should().HaveCount(1, "ainda não passou o minuto de espera");

        _world.Clock.Advance(TimeSpan.FromSeconds(1));
        (await _world.Dispatch()).Should().Be(1);

        _world.Messages.Sent.Should().HaveCount(2);
        OnlyNotice.Attempts.Should().Be(2);
        OnlyNotice.SentAt.Should().NotBeNull();
    }

    [Fact]
    public async Task TheSecondFailure_WaitsFiveMinutes_AndTheThirdTrySucceeds()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Script(Failed, Failed);

        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromMinutes(4).Add(TimeSpan.FromSeconds(59)));
        (await _world.Dispatch()).Should().Be(0);
        _world.Messages.Sent.Should().HaveCount(2);

        _world.Clock.Advance(TimeSpan.FromSeconds(1));
        (await _world.Dispatch()).Should().Be(1);

        _world.Messages.Sent.Should().HaveCount(3);
        OnlyNotice.Attempts.Should().Be(3);
        OnlyNotice.SentAt.Should().NotBeNull();
        OnlyNotice.GaveUpAt.Should().BeNull();
    }

    [Fact]
    public async Task AfterThreeFailures_TheDispatcherGivesUp_LogsAnError_AndNeverSendsAFourth()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Outcome = Failed;

        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromMinutes(5));
        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromDays(1));
        await _world.Dispatch();

        _world.Messages.Sent.Should().HaveCount(3);
        OnlyNotice.GaveUpAt.Should().NotBeNull();
        OnlyNotice.SentAt.Should().BeNull();
        var gaveUp = _world.Sink.Entries.Where(entry => entry.EventId == 5007).Should().ContainSingle().Subject;
        gaveUp.Level.Should().Be(LogLevel.Error);
        _world.Sink.Entries.Count(entry => entry.EventId == 5006).Should().Be(2, "as duas primeiras falhas avisam que haverá nova tentativa");
    }

    [Fact]
    public async Task ASendThatThrows_CountsAsAnAttempt_IsLogged_AndDoesNotStopTheOthers()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Throw = new InvalidOperationException("detalhe interno com 47999991234");

        var sent = await _world.Dispatch();

        sent.Should().Be(0);
        OnlyNotice.Attempts.Should().Be(1);
        OnlyNotice.IsPending.Should().BeTrue();
        var entry = _world.Sink.Entries.Should().Contain(candidate => candidate.EventId == 5009).Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Properties["ExceptionType"].Should().Be(nameof(InvalidOperationException));
        _world.Sink.Entries.Should().OnlyContain(candidate => !candidate.Message.Contains("47999991234", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ACancellationIsNotAFailure_ItStopsAndTheAttemptIsNotRetried()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Throw = new OperationCanceledException();

        var act = () => _world.Dispatch();

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ACancelledToken_StopsBeforeSendingAnything()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => _world.Dispatcher().DispatchDue(cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _world.Messages.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task AnApprovalNoticeForAProfileThatIsNotApproved_IsNotSent_AndIsClosed()
    {
        await _world.SubmitForReview();
        _world.Notices.Items.Add(Notice.Create(VerificationWorld.UserId, NoticeKind.Approved, _world.Clock.GetUtcNow()));
        _world.Profile.Status.Should().Be(VerificationStatus.InReview);

        var sent = await _world.Dispatch();

        sent.Should().Be(0);
        _world.Messages.Sent.Should().BeEmpty();
        OnlyNotice.GaveUpAt.Should().NotBeNull();
        _world.Sink.Entries.Should().Contain(entry => entry.EventId == 5008 && entry.Level == LogLevel.Information);
    }

    [Fact]
    public async Task AnAdjustmentThatThePersonAlreadyAnswered_IsNotSent()
    {
        await _world.SubmitForReview();
        await _world.RequestAdjustment("A selfie ficou escura.");
        (await _world.Submit()).IsSuccess.Should().BeTrue("a pessoa mandou de novo antes de o SMS sair");

        var sent = await _world.Dispatch();

        sent.Should().Be(0);
        _world.Messages.Sent.Should().BeEmpty();
        OnlyNotice.GaveUpAt.Should().NotBeNull();
        OnlyNotice.SentAt.Should().BeNull();
    }

    [Fact]
    public async Task ADecisionOfAProfileThatNoLongerExists_IsNotSent()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Profiles.Items.Clear();

        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().BeEmpty();
        OnlyNotice.GaveUpAt.Should().NotBeNull();
    }

    [Fact]
    public async Task WhenAnotherProcessWinsTheClaim_ThisOneSendsNothing_AndLeavesTheNoticeAlone()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Notices.LostToAnotherProcess.Add(OnlyNotice.Id);

        var sent = await _world.Dispatch();

        sent.Should().Be(0);
        _world.Messages.Sent.Should().BeEmpty();
        OnlyNotice.Attempts.Should().Be(0);
        OnlyNotice.IsPending.Should().BeTrue();
        _world.Sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task TheClaimIsTakenBeforeTheSend_SoACrashInTheMiddleSpendsTheAttempt()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        var attemptsWhenSending = -1;
        _world.Messages.OnSend = () => attemptsWhenSending = OnlyNotice.Attempts;

        await _world.Dispatch();

        attemptsWhenSending.Should().Be(1, "a tentativa já estava reservada quando o provedor foi chamado");
    }

    [Fact]
    public async Task ALeftoverWithoutAttemptsLeft_IsClosedWithoutSending()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        var notice = OnlyNotice;
        notice.StartAttempt(_world.Clock.GetUtcNow());
        notice.StartAttempt(_world.Clock.GetUtcNow().AddMinutes(1));
        notice.StartAttempt(_world.Clock.GetUtcNow().AddMinutes(6));
        _world.Clock.Advance(TimeSpan.FromMinutes(30));

        var sent = await _world.Dispatch();

        sent.Should().Be(0);
        _world.Messages.Sent.Should().BeEmpty();
        notice.GaveUpAt.Should().NotBeNull();
        notice.Attempts.Should().Be(3);
        _world.Sink.Entries.Should().Contain(entry => entry.EventId == 5007 && entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task EachCall_LooksAtMostAtTwentyNotices_ThenTheRestWaitForTheNextCall()
    {
        for (var index = 0; index < 25; index++)
        {
            _world.Notices.Items.Add(Notice.Create(Guid.NewGuid(), NoticeKind.Approved, _world.Clock.GetUtcNow().AddSeconds(index)));
        }

        _world.Clock.Advance(TimeSpan.FromMinutes(10));
        var firstCall = await _world.Dispatch();

        _world.Notices.Limits.Should().Equal(NoticeDispatcher.BatchSize);
        NoticeDispatcher.BatchSize.Should().Be(20);
        firstCall.Should().Be(0, "nenhum desses cadastros existe mais: todos os avisos são encerrados, e só 20 por chamada");
        _world.Notices.Items.Count(notice => notice.GaveUpAt != null).Should().Be(20);
        _world.Notices.Items.Count(notice => notice.IsPending).Should().Be(5);
    }

    [Fact]
    public async Task ASendThatFailsForOnePerson_DoesNotBlockTheNextPerson()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        var other = ProfessionalProfile.Create(Guid.NewGuid(), ["cleaning"], ["blumenau"], null, TestCatalog.Options, _world.Clock.GetUtcNow()).Value;
        _world.Profiles.Items.Add(other);
        other.Submit(VerificationWorld.AllFour, _world.Clock.GetUtcNow()).IsSuccess.Should().BeTrue();
        other.Approve(VerificationWorld.ReviewerId, _world.Clock.GetUtcNow()).IsSuccess.Should().BeTrue();
        _world.Notices.Items.Add(Notice.Create(other.UserId, NoticeKind.Approved, _world.Clock.GetUtcNow().AddSeconds(1)));
        _world.Messages.Script(Failed);

        var sent = await _world.Dispatch();

        sent.Should().Be(1);
        _world.Messages.Sent.Select(message => message.UserId).Should().Equal(VerificationWorld.UserId, other.UserId);
    }

    [Fact]
    public async Task TheLogs_NeverCarryThePersonThePhoneOrTheText()
    {
        await _world.SubmitForReview();
        await _world.Approve();
        _world.Messages.Script(Failed);

        await _world.Dispatch();
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        await _world.Dispatch();

        _world.Sink.Entries.Should().NotBeEmpty();
        foreach (var entry in _world.Sink.Entries)
        {
            var everything = entry.Message + " " + string.Join(' ', entry.Properties.Values);
            everything.Should().NotContain(VerificationWorld.UserId.ToString());
            everything.Should().NotContain(NoticeTexts.Approved);
            everything.Should().NotContain(OnlyNotice.Id.ToString());
        }
    }
}

/// <summary>O SMS a quem estava na lista de espera de uma cidade que foi ligada.</summary>
public class CityOpeningNoticeTests
{
    private const int Chapeco = 4204202;

    private readonly VerificationWorld _world = new();
    private readonly Guid _person = Guid.NewGuid();
    private readonly ServedCity _city;

    public CityOpeningNoticeTests()
    {
        _city = ServedCity.Add(new Municipality(Chapeco, "Chapecó", "SC"), []).Value;
        _world.Catalog.Cities.Add(_city);
        _world.WaitingList.Entries.Add(new WaitingListEntry(_person, Chapeco, _world.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task WhileTheCityIsOff_NobodyIsTexted_AndEveryoneKeepsWaiting()
    {
        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().BeEmpty();
        _world.WaitingList.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task WhenTheCityIsOn_WhoWaitedIsTextedOnce_AndLeavesTheList()
    {
        _city.SetActive(true);

        (await _world.Dispatch()).Should().Be(1);
        _world.Clock.Advance(TimeSpan.FromHours(1));
        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().Equal((_person, "Zelafy: chegamos a Chapeco! Abra zelafy.com para pedir seus orcamentos."));
        _world.WaitingList.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task IfTheCityIsTurnedOffBeforeTheTextGoes_ThePersonGoesBackToTheList()
    {
        _city.SetActive(true);
        _world.Messages.Script(Result.Failure(Error.Failure("identity.text.send_failed", "Falhou.")));
        await _world.Dispatch();

        _city.SetActive(false);
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().HaveCount(1, "só a tentativa que falhou");
        var entry = _world.WaitingList.Entries.Should().ContainSingle().Subject;
        (entry.UserId, entry.IbgeCode).Should().Be((_person, Chapeco));
        _world.Notices.Items.Single().GaveUpAt.Should().NotBeNull();
    }
}

public class NoticeTextsTests
{
    [Theory]
    [InlineData(NoticeKind.Approved)]
    [InlineData(NoticeKind.NeedsAdjustment)]
    public void EveryKind_HasATextOfASingleSegmentInPlainAscii_WithoutALink(NoticeKind kind)
    {
        var text = NoticeTexts.For(kind);

        text.Length.Should().BeInRange(1, 160, "acima de 160 caracteres o SMS vira dois e custa o dobro");
        text.All(character => character >= ' ' && character <= '~').Should().BeTrue("acentos tornam o SMS de 70 caracteres por segmento");
        text.Should().NotContain("http").And.NotContain("www").And.NotContain(".com");
        text.Should().StartWith("Zelafy:", "quem recebe precisa saber de quem é");
    }

    [Fact]
    public void EveryDecision_HasAText()
    {
        foreach (var kind in new[] { NoticeKind.Approved, NoticeKind.NeedsAdjustment })
        {
            var act = () => NoticeTexts.For(kind);

            act.Should().NotThrow(kind.ToString());
        }
    }

    [Fact]
    public void TheTwoTexts_AreDifferent()
    {
        NoticeTexts.For(NoticeKind.Approved)
            .Should().NotBe(NoticeTexts.For(NoticeKind.NeedsAdjustment));
    }

    [Fact]
    public void AKindOutsideTheEnum_HasNoTextInsteadOfAWrongOne()
    {
        var act = () => NoticeTexts.For((NoticeKind)99);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("Chapecó", "Chapeco")]
    [InlineData("São João do Itaperiú", "Sao Joao do Itaperiu")]
    [InlineData("Herval d'Oeste", "Herval d'Oeste")]
    public void TheTextOfACity_FitsOneSegmentInPlainAscii(string city, string plain)
    {
        var text = NoticeTexts.CityOpened(city);

        text.Should().Be($"Zelafy: chegamos a {plain}! Abra zelafy.com para pedir seus orcamentos.");
        text.All(character => character >= ' ' && character <= '~').Should().BeTrue();
    }

    [Fact]
    public void EvenTheLongestCityName_FitsOneSegment()
        => NoticeTexts.CityOpened(new string('x', ServedCity.MaxNameLength)).Length.Should().BeLessThanOrEqualTo(160);

    [Fact]
    public void ANewOrder_SaysWhatAndWhere_InPlainAscii()
        => NoticeTexts.NewOrder("Balneário Camboriú", "Elétrica", "Chuveiro")
            .Should().Be("Zelafy: novo pedido em Balneario Camboriu: Eletrica, Chuveiro. Abra zelafy.com para enviar sua proposta.");

    [Theory]
    [InlineData(60, 60, 60)]
    [InlineData(60, 10, 60)]
    [InlineData(20, 30, 40)]
    public void ANewOrder_WithLongNames_StillFitsOneSegment(int city, int category, int service)
    {
        var text = NoticeTexts.NewOrder(new string('c', city), new string('k', category), new string('s', service));

        text.Length.Should().BeLessThanOrEqualTo(160);
        text.Should().StartWith($"Zelafy: novo pedido em {new string('c', city)}").And.EndWith(". Abra zelafy.com para enviar sua proposta.");
    }

    [Theory]
    [InlineData(DayPeriod.Morning, " de manha")]
    [InlineData(DayPeriod.Afternoon, " a tarde")]
    [InlineData(DayPeriod.Any, "")]
    public void AHire_SaysWhatAndWhen_AndDropsWhatDoesNotFit(DayPeriod period, string when)
    {
        var day = new DateOnly(2027, 1, 5);
        var name = new string('x', 40);

        NoticeTexts.Hired("Elétrica", "Chuveiro", day, period)
            .Should().Be($"Zelafy: voce foi contratado! Eletrica, Chuveiro, 05/01{when}. Abra zelafy.com para ver o endereco.");
        NoticeTexts.Hired(name, new string('x', 80), day, period).Should().Be($"Zelafy: voce foi contratado! {name}, 05/01{when}. Abra zelafy.com para ver o endereco.");
        NoticeTexts.Hired(new string('x', 200), name, day, period).Should().Be($"Zelafy: voce foi contratado! 05/01{when}. Abra zelafy.com para ver o endereco.");
        NoticeTexts.ClientCancelled("Elétrica", "Chuveiro", day).Should().Be("Zelafy: o cliente cancelou o servico de Eletrica, Chuveiro, de 05/01. Veja em zelafy.com.");
        NoticeTexts.ClientCancelled(name, new string('x', 80), day).Should().Be($"Zelafy: o cliente cancelou o servico de {name}, de 05/01. Veja em zelafy.com.");
        NoticeTexts.ClientCancelled(new string('x', 200), name, day).Should().Be("Zelafy: o cliente cancelou o servico de 05/01. Veja em zelafy.com.");
        NoticeTexts.ProCancelled(day).Length.Should().BeLessThanOrEqualTo(160);
    }

    [Fact]
    public void TheFirstProposal_SaysOfWhatOrder_AndFitsOneSegment()
    {
        NoticeTexts.FirstProposal("Elétrica").Should().Be("Zelafy: seu pedido de Eletrica recebeu a primeira proposta. Abra zelafy.com para comparar.");
        NoticeTexts.FirstProposal(new string('x', ServiceCategory.MaxNameLength)).Length.Should().BeLessThanOrEqualTo(160);
    }
}
