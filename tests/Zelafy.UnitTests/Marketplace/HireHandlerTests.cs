using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.Payments;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Contratar e pagar: o Pix e o cartão, o que se vê antes e depois, e quando duas coisas acontecem juntas.</summary>
public class HireHandlerTests
{
    private readonly HireWorld _world = new();

    [Fact]
    public async Task TheCheckout_ShowsWhatThePersonIsAboutToPay()
    {
        var (order, proposal) = await _world.AnOffer();

        (await _world.Offers.Offer(order, proposal)).Value.Hired.Should().BeFalse();
        var view = (await _world.Checkout(order, proposal)).Value;

        (view.Offer.Id, view.Offer.PriceCents, view.Offer.Professional).Should().Be((proposal, 21_000, "Rafael P."));
        (view.Address.Street, view.Service.Service).Should().Be(("Rua de Teste", "Chuveiro"));
        view.FreeCancellationUntil.Should().Be(new DateTimeOffset(2027, 1, 4, 11, 0, 0, TimeSpan.Zero));
        (view.Available, view.Simulated).Should().Be((true, true));
        _world.Contacts.Asked.Should().BeEmpty("o telefone é só para depois do pagamento");
    }

    [Fact]
    public async Task WithoutAProviderOrAFee_NobodyHires()
    {
        var (order, proposal) = await _world.AnOffer();
        _world.Offers.Hiring.FeeBasisPoints = null;
        await Refuses();

        _world.Offers.Hiring.FeeBasisPoints = 0;
        _world.Gateway.IsAvailable = false;
        await Refuses();

        async Task Refuses()
        {
            (await _world.Checkout(order, proposal)).Value.Available.Should().BeFalse();
            (await _world.Start(order, HireWorld.Pix(proposal))).Error.Should().Be(MarketplaceErrors.HiringUnavailable);
            _world.Hires.Items.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ServiceWithinADay_HasNoFreeCancellationToPromise()
    {
        var (order, proposal) = await _world.AnOffer(it => it with { Date = new DateOnly(2026, 12, 29), Period = "afternoon" });

        (await _world.Checkout(order, proposal)).Value.FreeCancellationUntil.Should().BeNull();
    }

    [Fact]
    public async Task TheHireIsSaved_BeforeAnythingIsCharged()
    {
        var (order, proposal) = await _world.AnOffer();
        var input = HireWorld.Card(proposal);

        (await _world.Start(order, input)).Value.Should().Be(input.Id);

        _world.Gateway.Charges.Should().BeEmpty();
        var hire = _world.Saved(input.Id);
        (hire.Status, hire.AmountCents, hire.FeeCents, hire.ProfessionalId).Should().Be((HireStatus.AwaitingPayment, 21_000, 2_100, ProposalWorld.Rafael));
    }

    [Fact]
    public async Task ACard_PaysAtOnce_AndOnlyThenTheContactShows()
    {
        var (order, proposal) = await _world.AnOffer();

        var hire = (await _world.Hire(order, HireWorld.Card(proposal))).Value;

        (hire.Status, hire.Method, hire.Professional, hire.Phone, hire.PixCode).Should().Be(("paid", "card", "Rafael Pereira", "+5547900000102", null));
        hire.PaidAt.Should().Be(_world.Clock.GetUtcNow());
        _world.Orders.Orders.Items.Single().Status.Should().Be(OrderStatus.Hired);
        _world.Orders.Proposals.Items.Single().Status.Should().Be(ProposalStatus.Hired);
        _world.Hires.Updated.Should().Equal(hire.Id);
        _world.Hires.PartiesUpdated.Should().Equal((order, proposal));

        var charge = _world.Gateway.Charges.Should().ContainSingle().Subject;
        (charge.Reference, charge.AmountCents, charge.CardToken, charge.Payer.Cpf).Should().Be((hire.Id, 21_000, "tok_teste", "52998224725"));
        charge.Description.Should().Be("Zelafy: Elétrica, Chuveiro");
        (await _world.Orders.Get(order)).Value.Status.Should().Be("hired");
        (await _world.Orders.List()).Single().Hired.Should().Be(new HiredView("Rafael P.", new DateOnly(2027, 1, 5), "morning"));
    }

    [Fact]
    public async Task APix_WaitsWithItsCode_AndTheContactDoesNotShow()
    {
        var (order, proposal) = await _world.AnOffer();

        var hire = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;

        (hire.Status, hire.Professional, hire.Phone, hire.Simulated).Should().Be(("paying", "Rafael P.", null, true));
        hire.PixCode.Should().StartWith("PIX-DE-TESTE");
        hire.ExpiresAt.Should().Be(_world.Clock.GetUtcNow().AddMinutes(30));
        _world.Gateway.Charges.Single().CardToken.Should().BeNull();
        _world.Contacts.Asked.Should().BeEmpty();
        var seen = (await _world.Orders.Get(order)).Value;
        (seen.Status, seen.Hire!.PixCode).Should().Be(("paying", hire.PixCode));
        (await _world.Orders.List()).Single().Status.Should().Be("paying");
        (await _world.Jobs()).Should().BeEmpty("antes do pagamento o profissional não sabe");
        (await _world.Job(hire.Id)).Error.Should().Be(MarketplaceErrors.HireNotFound);
    }

    [Fact]
    public async Task ThePixIsPaid_AndTheWaitingScreenLearnsIt()
    {
        var (order, proposal) = await _world.AnOffer();
        await _world.Hire(order, HireWorld.Pix(proposal));

        (await _world.Simulate(order, paid: true)).Value.Status.Should().Be("paid");

        (await _world.Orders.Get(order)).Value.Hire!.Phone.Should().Be("+5547900000102");
        (await _world.Simulate(order, paid: true)).Error.Should().Be(MarketplaceErrors.HireNotFound, "já está pago");
    }

    [Fact]
    public async Task ADeclinedCard_HiresNobody_AndAnotherTryWorks()
    {
        var (order, proposal) = await _world.AnOffer();

        (await _world.Hire(order, HireWorld.Card(proposal, HireWorld.DeclinedCard))).Value.Status.Should().Be("declined");

        var seen = (await _world.Orders.Get(order)).Value;
        (seen.Status, seen.Hire).Should().Be(("open", null));
        _world.Orders.Notices.Items.Should().NotContain(notice => notice.Kind == NoticeKind.Hired);
        (await _world.Hire(order, HireWorld.Card(proposal))).Value.Status.Should().Be("paid");
        _world.Hires.Items.Select(hire => hire.Status).Should().Equal(HireStatus.Declined, HireStatus.Paid);
    }

    [Theory]
    [InlineData("pix", "1", "marina@exemplo.com", null, "cpf_invalid")]
    [InlineData("pix", HireWorld.Cpf, "marina", null, "email_invalid")]
    [InlineData("card", HireWorld.Cpf, "marina@exemplo.com", null, "method_invalid")]
    [InlineData("card", HireWorld.Cpf, "marina@exemplo.com", "", "method_invalid")]
    [InlineData("boleto", HireWorld.Cpf, "marina@exemplo.com", "tok", "method_invalid")]
    [InlineData(null, HireWorld.Cpf, "marina@exemplo.com", "tok", "method_invalid")]
    public async Task WhatIsWrong_IsRefusedBeforeAnythingIsSaved(string? method, string cpf, string email, string? token, string code)
    {
        var (order, proposal) = await _world.AnOffer();
        var input = HireWorld.Pix(proposal) with { Method = method, Cpf = cpf, Email = email, CardToken = token };

        (await _world.Start(order, input)).Error.Code.Should().Be($"marketplace.hire.{code}");
        (await _world.Charge(order, input.Id, input)).Error.Code.Should().Be($"marketplace.hire.{code}");

        _world.Hires.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task ACardCodeTooLong_IsRefused()
    {
        var (order, proposal) = await _world.AnOffer();

        (await _world.Start(order, HireWorld.Card(proposal, new string('x', 201)))).Error.Should().Be(MarketplaceErrors.InvalidPaymentMethod);
        (await _world.Start(order, HireWorld.Card(proposal, new string('x', 200)))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task TheOrderOfAnotherPerson_DoesNotExist()
    {
        var (order, proposal, hire) = await _world.AHiredOrder();
        var stranger = Guid.NewGuid();
        var input = HireWorld.Card(proposal);

        (await _world.Checkout(order, proposal, stranger)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Start(order, input, stranger)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await _world.Charge(order, hire, input, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.CancelByClient(order, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Simulate(order, true, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Leave(hire, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Job(hire, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.JobPhoto(hire, stranger)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Jobs(stranger)).Should().BeEmpty();
    }

    [Fact]
    public async Task OnlyAProposalTheClientStillSees_CanBeHired()
    {
        var (order, proposal) = await _world.AnOffer();
        var (_, other) = await _world.AnOffer();
        (await _world.Start(order, HireWorld.Pix(other))).Error.Should().Be(MarketplaceErrors.ProposalNotFound, "é de outro pedido");
        (await _world.Checkout(order, other)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Start(order, HireWorld.Pix(proposal, Guid.Empty))).Error.Should().Be(MarketplaceErrors.HireNotFound);

        _world.Clock.Advance(TimeSpan.FromDays(9));
        (await _world.Start(order, HireWorld.Pix(proposal))).Error.Should().Be(MarketplaceErrors.ProposalNotFound, "o dia dela passou");
        await _world.Orders.Cancel(order);
        (await _world.Start(order, HireWorld.Pix(proposal))).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
    }

    [Fact]
    public async Task TheSameTryTwice_ChargesOnce()
    {
        var (order, proposal) = await _world.AnOffer();
        var input = HireWorld.Pix(proposal);

        var first = (await _world.Hire(order, input)).Value;
        var again = (await _world.Hire(order, input)).Value;

        again.Should().Be(first);
        _world.Gateway.Charges.Should().ContainSingle();
        var card = HireWorld.Card(proposal);
        await _world.Hire(order, card);
        (await _world.Hire(order, card)).Value.Status.Should().Be("paid");
        _world.Gateway.Charges.Should().HaveCount(2);
        _world.Orders.Notices.Items.Where(notice => notice.Kind == NoticeKind.Hired).Should().ContainSingle();
    }

    [Fact]
    public async Task TheTryOfAnotherOrder_IsNotReused()
    {
        var (order, proposal) = await _world.AnOffer();
        var (second, _) = await _world.AnOffer();
        var input = HireWorld.Pix(proposal);
        await _world.Hire(order, input);

        (await _world.Start(second, input)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Charge(second, input.Id, input)).Error.Should().Be(MarketplaceErrors.HireNotFound);
    }

    [Fact]
    public async Task WhoTradesThePixForTheCard_CannotPayTwice()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;

        var card = (await _world.Hire(order, HireWorld.Card(proposal))).Value;

        card.Status.Should().Be("paid");
        _world.Gateway.Cancelled.Should().Equal(pix.Id);
        (_world.Saved(pix.Id).Status, _world.Saved(pix.Id).PixCode).Should().Be((HireStatus.Expired, null));
    }

    [Fact]
    public async Task IfThePixWasPaidMeanwhile_ItIsTheOneThatCounts()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;
        _world.Gateway.Approve(pix.Id);

        var answer = (await _world.Hire(order, HireWorld.Card(proposal))).Value;

        (answer.Id, answer.Status, answer.Method).Should().Be((pix.Id, "paid", "pix"));
        _world.Hires.Items.Should().ContainSingle();
        _world.Gateway.Charges.Should().ContainSingle();
    }

    [Fact]
    public async Task AProviderThatDoesNotCancel_StopsTheSecondTry()
    {
        var (order, proposal) = await _world.AnOffer();
        await _world.Hire(order, HireWorld.Pix(proposal));
        _world.Gateway.OnCancel = new PaymentState(PaymentStatus.Pending);

        await _world.Invoking(it => it.Start(order, HireWorld.Card(proposal))).Should().ThrowAsync<InvalidOperationException>().WithMessage("*ainda pode ser paga*");

        _world.Hires.Items.Should().ContainSingle().Which.Status.Should().Be(HireStatus.AwaitingPayment);
    }

    [Fact]
    public async Task AHiredOrder_IsNotHiredAgain_NorCancelledAsAnOpenOne_NorQuoted()
    {
        var (order, proposal, _) = await _world.AHiredOrder();

        (await _world.Start(order, HireWorld.Pix(proposal))).Error.Should().Be(MarketplaceErrors.OrderHired);
        (await _world.Checkout(order, proposal)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Orders.Cancel(order)).Error.Should().Be(MarketplaceErrors.OrderHired);
        (await _world.Offers.Withdraw(proposal)).Error.Should().Be(MarketplaceErrors.ProposalHired);
        (await _world.Offers.Offers(order)).Value.Should().ContainSingle().Which.Id.Should().Be(proposal);
        (await _world.Offers.Offer(order, proposal)).Value.Hired.Should().BeTrue("o perfil de quem foi contratado continua aberto");
    }

    [Fact]
    public async Task TheOtherProposals_AreNotChosen()
    {
        var (order, proposal) = await _world.AnOffer();
        var thiago = Guid.NewGuid();
        _world.Offers.Hire(thiago, "Thiago A.");
        var late = Guid.NewGuid();
        _world.Offers.Hire(late, "Bruno C.");
        await _world.Offers.Send(order, null, thiago);

        await _world.Hire(order, HireWorld.Card(proposal));

        (await _world.Offers.Sent(thiago)).Single().Proposal.Status.Should().Be("not-chosen");
        (await _world.Offers.Open(order, thiago)).Value.Proposal!.Status.Should().Be("not-chosen");
        (await _world.Offers.Sent()).Should().BeEmpty("a contratada passa para os serviços");
        (await _world.Offers.Send(order, null, late)).Error.Should().Be(MarketplaceErrors.OrderClosedToProposals);
        (await _world.Offers.Offers(order)).Value.Should().ContainSingle();
        await _world.Offers.Dispatch();
        _world.Offers.Messages.Sent.Should().NotContain(sent => sent.UserId == thiago);
    }

    [Fact]
    public async Task AProposalBeingPaid_IsNotWithdrawn_UntilTheTimeIsOver()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;

        (await _world.Offers.Withdraw(proposal)).Error.Should().Be(MarketplaceErrors.ProposalBeingPaid);

        _world.Clock.Advance(TimeSpan.FromMinutes(30));
        (await _world.Offers.Withdraw(proposal)).IsSuccess.Should().BeTrue();
        _world.Saved(pix.Id).Status.Should().Be(HireStatus.Expired);
        _world.Gateway.Cancelled.Should().Equal(pix.Id);
    }

    [Fact]
    public async Task AProposalPaidAtTheLastInstant_IsNotWithdrawn()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;
        _world.Gateway.Approve(pix.Id);
        _world.Clock.Advance(TimeSpan.FromMinutes(31));

        (await _world.Offers.Withdraw(proposal)).Error.Should().Be(MarketplaceErrors.ProposalBeingPaid);

        _world.Saved(pix.Id).Status.Should().Be(HireStatus.Paid);
    }

    [Fact]
    public async Task AnotherProposalOfTheOrder_IsWithdrawnWhileOneIsBeingPaid()
    {
        var (order, proposal) = await _world.AnOffer();
        var thiago = Guid.NewGuid();
        _world.Offers.Hire(thiago, "Thiago A.");
        var other = (await _world.Offers.Send(order, null, thiago)).Value.Id;
        await _world.Hire(order, HireWorld.Pix(proposal));

        (await _world.Offers.Withdraw(other, thiago)).IsSuccess.Should().BeTrue();
        _world.Gateway.Cancelled.Should().BeEmpty();
    }

    [Fact]
    public async Task CancellingTheOrder_ClosesThePixFirst_AndAPaidOneWins()
    {
        var (order, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(order, HireWorld.Pix(proposal))).Value;
        (await _world.Orders.Cancel(order)).Value.Status.Should().Be("cancelled");
        _world.Saved(pix.Id).Status.Should().Be(HireStatus.Expired);

        var (second, offer) = await _world.AnOffer();
        var paid = (await _world.Hire(second, HireWorld.Pix(offer))).Value;
        _world.Gateway.Approve(paid.Id);
        var answer = (await _world.Orders.Cancel(second)).Value;
        (answer.Status, answer.Hire!.Status, answer.Photos).Should().Be(("hired", "paid", 1));
    }

    [Fact]
    public async Task AfterHalfAnHour_ThePixIsOver_EvenBeforeTheRoutine()
    {
        var (order, proposal) = await _world.AnOffer();
        var input = HireWorld.Pix(proposal);
        await _world.Hire(order, input);
        _world.Clock.Advance(TimeSpan.FromMinutes(30));

        var seen = (await _world.Orders.Get(order)).Value;
        (seen.Status, seen.Hire).Should().Be(("open", null));
        (await _world.Orders.List()).Single().Status.Should().Be("open");
        (await _world.Hire(order, input)).Value.Status.Should().Be("expired");
        (await _world.Simulate(order, true)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        (await _world.Hire(order, HireWorld.Pix(proposal))).Value.Status.Should().Be("paying");
    }

    [Fact]
    public async Task WhoTests_CanLetTheTimeRunOut_ButOnlyWithTheFakeProvider()
    {
        var (order, proposal) = await _world.AnOffer();
        await _world.Hire(order, HireWorld.Pix(proposal));
        _world.OtherGateway = new NoPaymentGateway();
        (await _world.Simulate(order, paid: true)).Error.Should().Be(MarketplaceErrors.HireNotFound);
        _world.OtherGateway = null;

        (await _world.Simulate(order, paid: false)).Value.Status.Should().Be("expired");

        (await _world.Orders.Get(order)).Value.Status.Should().Be("open");
    }

    [Fact]
    public async Task ThePersonWhoLeft_StillHasAName()
    {
        var (order, _, hire) = await _world.AHiredOrder();
        _world.Offers.Directory.Cards.Clear();
        _world.Contacts.Phones.Clear();

        var seen = (await _world.Orders.Get(order)).Value.Hire!;
        (seen.Professional, seen.Phone).Should().Be(("Profissional", null));
        (await _world.Orders.List()).Single().Hired!.Professional.Should().Be("Profissional");
        var job = (await _world.Job(hire)).Value;
        (job.Client, job.Contact!.Phone).Should().Be(("Cliente", null));
    }
}
