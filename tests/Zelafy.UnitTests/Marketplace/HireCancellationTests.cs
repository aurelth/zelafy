using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Os serviços contratados, o cancelamento dos dois lados, a devolução e os SMS de cada caso.</summary>
public class HireCancellationTests
{
    private readonly HireWorld _world = new();

    [Fact]
    public async Task TheJob_HasWhatItTakesToGetThere()
    {
        var (_, _, hire) = await _world.AHiredOrder();

        var line = (await _world.Jobs()).Should().ContainSingle().Subject;
        var job = (await _world.Job(hire)).Value;

        line.Should().Be(job.Summary);
        (line.Id, line.Status, line.City, line.Date, line.Period, line.AmountCents).Should().Be((hire, "hired", "Blumenau", new DateOnly(2027, 1, 5), "morning", 21_000));
        (job.Client, job.Contact!.Phone, job.Contact.Address.Street, job.Contact.Address.Complement)
            .Should().Be(("Marina Souza", "+5547900000101", "Rua de Teste", "Apto 302"));
        (job.FeeCents, job.IncludesMaterial, job.Details, job.Photos).Should().Be((2_100, true, "Chuveiro novo, troca e teste.", 1));
        job.Answers.Should().HaveCount(2);
        (await _world.JobPhoto(hire)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task TheClientUndoes_UntilADayBefore()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        _world.Clock.Advance(new DateTimeOffset(2027, 1, 4, 11, 0, 0, TimeSpan.Zero) - _world.Clock.GetUtcNow());

        (await _world.CancelByClient(order)).IsSuccess.Should().BeTrue();
        (await _world.CancelByClient(order)).IsSuccess.Should().BeTrue("repetir não muda nada");

        var saved = _world.Saved(hire);
        (saved.Status, saved.CancelledBy, saved.NeedsRefund).Should().Be((HireStatus.Cancelled, HireParty.Client, true));
        _world.Orders.Orders.Items.Single().Status.Should().Be(OrderStatus.Cancelled);
        _world.Hires.Updated.Where(id => id == hire).Should().HaveCount(2, "o pagamento e o cancelamento");
        _world.Orders.Discards.Pending.Should().ContainSingle("a foto do pedido vai embora");
        var seen = (await _world.Orders.Get(order)).Value;
        (seen.Status, seen.Hire!.Status, seen.Hire.CancelledBy, seen.Hire.Phone, seen.Hire.Professional).Should().Be(("cancelled", "cancelled", "client", null, "Rafael P."));
        _world.Orders.Notices.Items.Where(notice => notice.Kind == NoticeKind.ClientCancelled).Should().ContainSingle().Which.UserId.Should().Be(ProposalWorld.Rafael);
    }

    [Fact]
    public async Task WithinTheLastDay_TheClientDoesNotUndoAlone()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        _world.Clock.Advance(new DateTimeOffset(2027, 1, 4, 11, 0, 0, TimeSpan.Zero) - _world.Clock.GetUtcNow() + TimeSpan.FromTicks(1));

        (await _world.CancelByClient(order)).Error.Should().Be(MarketplaceErrors.TooLateToCancelHire);

        _world.Saved(hire).Status.Should().Be(HireStatus.Paid);
    }

    [Fact]
    public async Task WhatWasNeverPaid_IsNotUndone()
    {
        var (order, proposal) = await _world.AnOffer();
        (await _world.CancelByClient(order)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;

        (await _world.CancelByClient(order)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Leave(pix.Id)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Leave(Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.HireNotFound);
    }

    [Fact]
    public async Task TheProfessionalLeaves_AndTheOrderTakesProposalsAgain()
    {
        var (order, proposal, hire) = await _world.AHiredOrder();
        var thiago = Guid.NewGuid();
        _world.Offers.Hire(thiago, "Thiago A.");

        (await _world.Leave(hire)).IsSuccess.Should().BeTrue();
        (await _world.Leave(hire)).IsSuccess.Should().BeTrue();

        var saved = _world.Saved(hire);
        (saved.Status, saved.CancelledBy).Should().Be((HireStatus.Cancelled, HireParty.Professional));
        _world.Orders.Orders.Items.Single().Status.Should().Be(OrderStatus.Open);
        _world.Orders.Proposals.Items.Single().Status.Should().Be(ProposalStatus.Withdrawn);
        _world.Hires.PartiesUpdated.Should().Equal((order, proposal), (order, proposal));
        var seen = (await _world.Orders.Get(order)).Value;
        (seen.Status, seen.Hire!.CancelledBy, seen.Photos).Should().Be(("open", "professional", 1), "a tela conta por que o pedido voltou");
        _world.Orders.Notices.Items.Where(notice => notice.Kind == NoticeKind.ProCancelled).Should().ContainSingle().Which.UserId.Should().Be(OrderWorld.Client);

        var other = (await _world.Offers.Send(order, null, thiago)).Value.Id;
        (await _world.Hire(order, HireWorld.Card(other))).Value.Status.Should().Be("paid");
        (await _world.Orders.Get(order)).Value.Hire!.ProposalId.Should().Be(other);
    }

    [Fact]
    public async Task ACancelledJob_StaysOnTheList_WithoutTheContact()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        await _world.CancelByClient(order);

        var job = (await _world.Job(hire)).Value;

        (job.Summary.Status, job.Summary.CancelledBy, job.Contact, job.Client, job.Photos).Should().Be(("cancelled", "client", null, "Marina S.", 0));
        job.CancelledAt.Should().NotBeNull();
        System.Text.Json.JsonSerializer.Serialize(job).Should().NotContain("Rua de Teste").And.NotContain("+55");
        (await _world.JobPhoto(hire)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Jobs()).Should().ContainSingle();
    }

    [Fact]
    public async Task TheRoutine_AsksForTheRefundUntilItIsAccepted()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        await _world.CancelByClient(order);
        _world.Gateway.AcceptsRefunds = false;

        await _world.Reconcile(hire);
        _world.Saved(hire).NeedsRefund.Should().BeTrue();
        _world.Orders.Sink.Entries.Should().Contain(entry => entry.EventId == 5013);

        _world.Gateway.AcceptsRefunds = true;
        await _world.Reconcile(hire);
        await _world.Reconcile(hire);

        _world.Gateway.Refunded.Should().Equal(hire, hire);
        _world.Saved(hire).RefundedAt.Should().Be(_world.Clock.GetUtcNow());
        (await _world.Orders.Get(order)).Value.Hire!.RefundedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task TheRoutine_FindsThePaymentNobodySaw()
    {
        var (order, proposal) = await _world.AnOffer();
        _world.Gateway.LoseTheAnswer = true;
        var input = HireWorld.Card(proposal);
        await _world.Start(order, input);
        await _world.Invoking(it => it.Charge(order, input.Id, input)).Should().ThrowAsync<HttpRequestException>();
        _world.Saved(input.Id).Status.Should().Be(HireStatus.AwaitingPayment);

        await _world.Reconcile(input.Id);

        _world.Saved(input.Id).Status.Should().Be(HireStatus.Paid);
        _world.Orders.Orders.Items.Single().Status.Should().Be(OrderStatus.Hired);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending, HireStatus.AwaitingPayment)]
    [InlineData(PaymentStatus.Cancelled, HireStatus.AwaitingPayment)]
    [InlineData(PaymentStatus.Declined, HireStatus.Declined)]
    [InlineData(PaymentStatus.Approved, HireStatus.Paid)]
    public async Task WithinTheTime_TheRoutineOnlyActsOnWhatIsSettled(PaymentStatus answer, HireStatus status)
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;
        _world.Gateway.OnFind = new PaymentState(answer);

        await _world.Reconcile(pix.Id);

        _world.Saved(pix.Id).Status.Should().Be(status);
        _world.Gateway.Cancelled.Should().BeEmpty();
    }

    [Fact]
    public async Task PastTheTime_TheRoutineClosesIt_UnlessItWasPaid()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;
        var (second, offer) = await _world.AnOffer();
        var paid = (await _world.Hire(second, HireWorld.Pix(offer))).Value;
        _world.Gateway.Approve(paid.Id);
        _world.Clock.Advance(TimeSpan.FromMinutes(30));

        await _world.Reconcile(pix.Id);
        await _world.Reconcile(paid.Id);
        await _world.Reconcile(paid.Id);

        (_world.Saved(pix.Id).Status, _world.Saved(paid.Id).Status).Should().Be((HireStatus.Expired, HireStatus.Paid));
        (await _world.Reconcile(Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.HireNotFound);
    }

    [Fact]
    public async Task TheTexts_TellTheProfessionalHeWasHired_AndEachSideOfTheOther()
    {
        await _world.Offers.Dispatch();
        var (order, _, _) = await _world.AHiredOrder();
        await _world.Offers.Dispatch();
        await _world.CancelByClient(order);
        await _world.Offers.Dispatch();
        var (_, _, second) = await _world.AHiredOrder(it => it with { Period = "afternoon" });
        await _world.Offers.Dispatch();
        await _world.Leave(second);
        await _world.Offers.Dispatch();

        const string First = "Zelafy: seu pedido de Eletrica recebeu a primeira proposta. Abra zelafy.com para comparar.";
        _world.Offers.Messages.Sent.Where(sent => sent.Text != First).Should().Equal(
            (ProposalWorld.Rafael, "Zelafy: voce foi contratado! Eletrica, Chuveiro, 05/01 de manha. Abra zelafy.com para ver o endereco."),
            (ProposalWorld.Rafael, "Zelafy: o cliente cancelou o servico de Eletrica, Chuveiro, de 05/01. Veja em zelafy.com."),
            (ProposalWorld.Rafael, "Zelafy: voce foi contratado! Eletrica, Chuveiro, 05/01 a tarde. Abra zelafy.com para ver o endereco."),
            (OrderWorld.Client, "Zelafy: o profissional nao podera fazer o servico de 05/01. Seu dinheiro vai voltar. Abra zelafy.com para escolher outra proposta."));
    }

    [Fact]
    public async Task WhatWasUndoneBeforeTheText_IsToldOnlyAsUndone()
    {
        var (order, _, _) = await _world.AHiredOrder();
        await _world.CancelByClient(order);

        await _world.Offers.Dispatch();

        _world.Offers.Messages.Sent.Should().ContainSingle().Which.Text.Should().Contain("cancelou");
    }

    [Fact]
    public async Task WhatThePayerTyped_NeverReachesTheLogs()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        await _world.CancelByClient(order);
        await _world.Reconcile(hire);

        string.Join('\n', _world.Orders.Sink.Entries.Select(entry => entry.Message))
            .Should().NotBeEmpty().And.NotContain("529").And.NotContain("exemplo.com").And.NotContain("tok_").And.NotContain("+55");
    }
}
