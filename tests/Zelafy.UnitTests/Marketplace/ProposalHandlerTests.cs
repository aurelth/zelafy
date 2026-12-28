using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Quem vê o quê e quando: o painel do profissional, o envio, a retirada e o que o cliente compara.</summary>
public class ProposalHandlerTests
{
    private readonly ProposalWorld _world = new();

    [Fact]
    public async Task ThePanel_ShowsTheNewOrder_WithNoMoreThanTheNeighborhood()
    {
        var id = await _world.AnOrder();

        var line = (await _world.Panel()).Value.Should().ContainSingle().Subject;
        var opened = (await _world.Open(id)).Value;

        (line.Id, line.Neighborhood, line.City, line.State, line.Photos).Should().Be((id, "Centro", "Blumenau", "SC", 1));
        line.Schedule.Should().Be(new OrderScheduleView("date", new DateOnly(2027, 1, 5), "any"));
        (opened.Client, opened.Description, opened.Photos, opened.Proposal).Should().Be(("Marina S.", "O chuveiro parou de esquentar.", 1, null));
        opened.Answers.Select(answer => answer.Values[0]).Should().Equal("Trocar", "Apartamento");
        System.Text.Json.JsonSerializer.Serialize(new { line, opened })
            .Should().NotContain("Rua de Teste").And.NotContain("Apto 302").And.NotContain("89010100").And.NotContain("9****").And.NotContain(OrderWorld.Client.ToString());
        (await _world.OpenPhoto(id)).IsSuccess.Should().BeTrue();
        (await _world.OpenPhoto(id, 2)).Error.Should().Be(MarketplaceErrors.OrderPhotoUnavailable);
        _world.Proposals.Limits.Should().Equal(100);
    }

    [Fact]
    public async Task WhoIsNotVerified_SeesAndSendsNothing()
    {
        var id = await _world.AnOrder();
        var waiting = Guid.NewGuid();
        _world.Hire(waiting, "Thiago A.", approved: false);

        foreach (var person in new[] { waiting, Guid.NewGuid() })
        {
            (await _world.Panel(person)).Error.Should().Be(MarketplaceErrors.ProfessionalNotVerified);
            (await _world.Open(id, person)).Error.Should().Be(MarketplaceErrors.ProfessionalNotVerified);
            (await _world.OpenPhoto(id, 1, person)).Error.Should().Be(MarketplaceErrors.ProfessionalNotVerified);
            (await _world.Send(id, null, person)).Error.Should().Be(MarketplaceErrors.ProfessionalNotVerified);
        }

        _world.Proposals.Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData("service")]
    [InlineData("city")]
    [InlineData("own")]
    [InlineData("missing")]
    public async Task AnOrderOutOfReach_DoesNotExistForTheProfessional(string what)
    {
        _world.Orders.Open(new Municipality(4208302, "Itapema", "SC"));
        var id = await _world.AnOrder();
        var other = what == "own" ? OrderWorld.Client : Guid.NewGuid();
        _world.Hire(other, "Outro P.", service: what == "service" ? "electrical-off" : "electrical-shower", city: what == "city" ? "itapema-sc" : "blumenau-sc");
        var asked = what == "missing" ? Guid.NewGuid() : id;

        if (what != "missing")
        {
            (await _world.Panel(other)).Value.Should().BeEmpty();
        }

        (await _world.Open(asked, other)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await _world.OpenPhoto(asked, 1, other)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await _world.Send(asked, null, other)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
    }

    [Fact]
    public async Task ASentProposal_LeavesTheNewOnes_AndTheClientCompares()
    {
        var photo = Guid.NewGuid();
        var thiago = Guid.NewGuid();
        _world.Hire(thiago, "Thiago A.", photo: photo);
        var order = await _world.AnOrder();
        var input = ProposalWorld.AProposal();

        var sent = (await _world.Send(order, input)).Value;
        await _world.Send(order, ProposalWorld.AProposal() with { PriceCents = 9_000, IncludesMaterial = false, Period = "any" }, thiago);

        (sent.Id, sent.Status, sent.PriceCents, sent.IncludesMaterial, sent.Details, sent.Date, sent.Period)
            .Should().Be((input.Id, "sent", 21_000, true, "Chuveiro novo, troca e teste.", new DateOnly(2027, 1, 5), "morning"));
        (await _world.Panel()).Value.Should().BeEmpty();
        (await _world.Open(order)).Value.Proposal.Should().Be(sent);
        (await _world.Sent()).Should().ContainSingle().Which.Proposal.Should().Be(sent);

        var offers = (await _world.Offers(order)).Value;
        offers.Select(offer => (offer.Professional, offer.HasPhoto, offer.PriceCents, offer.IncludesMaterial, offer.Period))
            .Should().Equal(("Rafael P.", false, 21_000, true, "morning"), ("Thiago A.", true, 9_000, false, "any"));
        var profile = (await _world.Offer(order, sent.Id)).Value;
        profile.Offer.Should().Be(offers[0]);
        (profile.About, profile.Services.Single(), profile.Cities.Single()).Should().Be(("Eletricista há 12 anos.", "electrical-shower", "blumenau-sc"));
        (await _world.WhoOffers(order, sent.Id)).Value.Should().Be(ProposalWorld.Rafael);
        _world.Orders.Orders.Locked.Should().Equal(OrderWorld.Client, OrderWorld.Client, OrderWorld.Client);
    }

    [Fact]
    public async Task OnlyTheClientOfTheOrder_SeesTheOffersAndTheProfile()
    {
        var order = await _world.AnOrder();
        var another = await _world.AnOrder();
        var sent = (await _world.Send(order)).Value.Id;
        var stranger = Guid.NewGuid();

        (await _world.Offers(order, stranger)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await _world.Offer(order, sent, stranger)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.WhoOffers(order, sent, stranger)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Offer(another, sent)).Error.Should().Be(MarketplaceErrors.ProposalNotFound, "a proposta é de outro pedido");
        (await _world.WhoOffers(another, sent)).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
    }

    [Fact]
    public async Task SendingTheSameAgain_GivesTheSame_AndAnotherOneIsRefusedUntilTheFirstIsWithdrawn()
    {
        var order = await _world.AnOrder();
        var input = ProposalWorld.AProposal();
        await _world.Send(order, input);

        (await _world.Send(order, input with { PriceCents = 5_000 })).Value.PriceCents.Should().Be(21_000);
        (await _world.Send(order)).Error.Should().Be(MarketplaceErrors.ProposalAlreadySent);
        _world.Proposals.Items.Should().HaveCount(1);

        (await _world.Withdraw(input.Id)).IsSuccess.Should().BeTrue();
        (await _world.Withdraw(input.Id)).IsSuccess.Should().BeTrue("repetir não muda nada");
        _world.Proposals.Withdrawn.Should().Equal(input.Id);
        (await _world.Offers(order)).Value.Should().BeEmpty();
        (await _world.Sent()).Should().BeEmpty();
        (await _world.Panel()).Value.Should().ContainSingle("o pedido volta a ser novo para ele");

        (await _world.Send(order, input)).Error.Should().Be(MarketplaceErrors.ProposalNotFound, "o id é o da retirada");
        (await _world.Send(order, ProposalWorld.AProposal(Guid.Empty))).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Send(order)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task OnlyItsOwner_WithdrawsAProposal()
    {
        var sent = (await _world.Send(await _world.AnOrder())).Value.Id;

        (await _world.Withdraw(sent, Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        (await _world.Withdraw(Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.ProposalNotFound);
        _world.Proposals.Withdrawn.Should().BeEmpty();
    }

    [Theory]
    [InlineData("price")]
    [InlineData("day")]
    [InlineData("period")]
    public async Task WhatDoesNotFit_IsRefused_AndNobodyIsTold(string what)
    {
        var order = await _world.AnOrder();
        var good = ProposalWorld.AProposal();

        var (bad, error) = what switch
        {
            "price" => (good with { PriceCents = null }, MarketplaceErrors.InvalidProposalPrice),
            "day" => (good with { Date = new DateOnly(2026, 12, 27) }, MarketplaceErrors.InvalidProposalSchedule),
            _ => (good with { Period = "night" }, MarketplaceErrors.InvalidProposalSchedule),
        };

        (await _world.Send(order, bad)).Error.Should().Be(error);
        (_world.Proposals.Items.Count, _world.Orders.Notices.Items.Count).Should().Be((0, 0));
    }

    [Fact]
    public async Task ACancelledOrder_TakesNoMoreProposals_AndTheSentOnesSaySo()
    {
        var order = await _world.AnOrder();
        await _world.Send(order);
        var thiago = Guid.NewGuid();
        _world.Hire(thiago, "Thiago A.");

        await _world.Orders.Cancel(order);

        (await _world.Send(order, null, thiago)).Error.Should().Be(MarketplaceErrors.OrderClosedToProposals);
        (await _world.Open(order, thiago)).Error.Should().Be(MarketplaceErrors.OrderClosedToProposals);
        (await _world.Panel(thiago)).Value.Should().BeEmpty();
        (await _world.Open(order)).Value.Proposal!.Status.Should().Be("order-cancelled");
        (await _world.Sent()).Single().Proposal.Status.Should().Be("order-cancelled");
        (await _world.Offers(order)).Value.Should().BeEmpty();
    }

    [Fact]
    public async Task AProposalWhoseDayPassed_LeavesTheComparison_AndStaysWithTheProfessional()
    {
        var order = await _world.AnOrder(input => input with { Timing = "flexible" });
        await _world.Send(order, ProposalWorld.AProposal() with { Date = new DateOnly(2026, 12, 29) });
        (await Count()).Should().Be(1);

        _world.Clock.Advance(TimeSpan.FromDays(2));

        (await _world.Offers(order)).Value.Should().BeEmpty();
        (await _world.Sent()).Single().Proposal.Status.Should().Be("expired");
        (await Count()).Should().Be(0, "a lista de pedidos conta o que há para comparar");

        async Task<int> Count()
            => (await new Zelafy.Marketplace.Application.Features.Orders.ListOrdersHandler(_world.Orders.Orders, _world.Proposals, _world.Clock)
                .Handle(new(OrderWorld.Client), default)).Value.Single().Proposals;
    }

    [Theory]
    [InlineData("date", 8, true)]
    [InlineData("date", 9, false)]
    [InlineData("soon", 30, true)]
    [InlineData("flexible", 31, false)]
    public async Task AnOrder_TakesProposalsUntilItsDay_OrForThirtyDays(string timing, int daysLater, bool takes)
    {
        var order = await _world.AnOrder(input => input with { Timing = timing });
        _world.Clock.Advance(TimeSpan.FromDays(daysLater));
        var day = DateOnly.FromDateTime(_world.Clock.GetUtcNow().Date).AddDays(1);

        var answer = await _world.Send(order, ProposalWorld.AProposal() with { Date = day });

        (await _world.Panel()).Value.Should().HaveCount(0);
        answer.IsSuccess.Should().Be(takes);
        if (!takes)
        {
            answer.Error.Should().Be(MarketplaceErrors.OrderClosedToProposals);
        }

        _world.Orders.Orders.Items.Single().Status.Should().Be(OrderStatus.Open, "para quem pediu ele segue aberto");
    }

    [Fact]
    public async Task TheFirstProposal_TextsTheClient_OnlyOnce_EvenAfterAWithdrawal()
    {
        _world.Hire(Guid.Parse("33333333-2222-3333-4444-555555555555"), "Thiago A.");
        var order = await _world.AnOrder();
        var first = (await _world.Send(order)).Value.Id;

        (await _world.Dispatch()).Should().Be(1);
        await _world.Withdraw(first);
        await _world.Send(order);
        await _world.Send(order, null, Guid.Parse("33333333-2222-3333-4444-555555555555"));
        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().Equal((OrderWorld.Client, "Zelafy: seu pedido de Eletrica recebeu a primeira proposta. Abra zelafy.com para comparar."));
    }

    [Fact]
    public async Task WhatChangedBeforeTheText_IsNotTold()
    {
        var order = await _world.AnOrder();
        await _world.Withdraw((await _world.Send(order)).Value.Id);
        var cancelled = await _world.AnOrder();
        await _world.Send(cancelled);
        _world.Orders.Notices.Items.Add(Notice.ForOrder(ProposalWorld.Rafael, NoticeKind.NewOrder, cancelled, _world.Clock.GetUtcNow()));
        _world.Orders.Notices.Items.Add(Notice.ForOrder(ProposalWorld.Rafael, NoticeKind.NewOrder, Guid.NewGuid(), _world.Clock.GetUtcNow()));
        _world.Orders.Notices.Items.Add(Notice.ForOrder(ProposalWorld.Rafael, NoticeKind.Approved, order, _world.Clock.GetUtcNow()));
        await _world.Orders.Cancel(cancelled);

        (await _world.Dispatch()).Should().Be(0);

        _world.Messages.Sent.Should().BeEmpty();
        _world.Orders.Notices.Items.Should().HaveCount(5).And.OnlyContain(notice => notice.GaveUpAt != null);
    }

    [Fact]
    public async Task ANewOrder_IsToldToTheProfessional()
    {
        var order = await _world.AnOrder();
        _world.Orders.Notices.Items.Add(Notice.ForOrder(ProposalWorld.Rafael, NoticeKind.NewOrder, order, _world.Clock.GetUtcNow()));

        (await _world.Dispatch()).Should().Be(1);

        _world.Messages.Sent.Should().Equal((ProposalWorld.Rafael, "Zelafy: novo pedido em Blumenau: Eletrica, Chuveiro. Abra zelafy.com para enviar sua proposta."));
    }
}
