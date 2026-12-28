using System.Text;
using Zelafy.Marketplace.Application.Features.GetServiceQuestions;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Features.SubmitOrder;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Marketplace;

public class OrderHandlerTests
{
    private readonly OrderWorld _world = new();

    [Fact]
    public async Task AnOrder_KeepsWhatThePersonChoseAndAnswered()
    {
        var input = _world.AnOrder();

        var view = (await _world.Submit(input, null, OrderWorld.Photo(), OrderWorld.Photo(800, 600))).Value;

        view.Id.Should().Be(input.Id);
        view.Status.Should().Be("open");
        view.Service.Should().Be(new OrderServiceView("Elétrica", "Chuveiro", "leaf"));
        view.Answers.Select(answer => (answer.Question, string.Join('+', answer.Values), answer.Common))
            .Should().Equal(("O que você precisa?", "Trocar", false), ("Como é o imóvel?", "Apartamento", true));
        view.Address.Should().Be(new OrderAddressView("89010100", "Rua de Teste", "120", "Apto 302", "Centro", "Blumenau", "SC"));
        view.Schedule.Should().Be(new OrderScheduleView("date", new DateOnly(2027, 1, 5), "any"));
        view.Photos.Should().Be(2);
        view.CreatedAt.Should().Be(_world.Clock.GetUtcNow());
        var order = _world.Orders.Items.Should().ContainSingle().Subject;
        (order.ClientId, order.ServiceCode, order.Address.IbgeCode).Should().Be((OrderWorld.Client, "electrical-shower", OrderWorld.Blumenau));
        _world.Orders.Locked.Should().Equal(OrderWorld.Client);
        _world.Storage.Files.Keys.Should().BeEquivalentTo(_world.Orders.Photos.Select(photo => photo.StorageKey));
        _world.Orders.Photos.Select(photo => photo.Position).Should().Equal(1, 2);
    }

    public static TheoryData<string, Error> WhatCanBeWrong => new()
    {
        { "service-off", MarketplaceErrors.OrderServiceUnavailable },
        { "service-missing", MarketplaceErrors.OrderServiceUnavailable },
        { "category-off", MarketplaceErrors.OrderServiceUnavailable },
        { "no-answers", MarketplaceErrors.InvalidOrderAnswers },
        { "common-unanswered", MarketplaceErrors.InvalidOrderAnswers },
        { "past-day", MarketplaceErrors.InvalidOrderSchedule },
        { "no-timing", MarketplaceErrors.InvalidOrderSchedule },
        { "unknown-period", MarketplaceErrors.InvalidOrderSchedule },
        { "postal-code", MarketplaceErrors.InvalidPostalCode },
        { "no-number", MarketplaceErrors.InvalidOrderAddress },
        { "short-description", MarketplaceErrors.InvalidOrderDescription },
        { "no-description", MarketplaceErrors.InvalidOrderDescription },
        { "long-description", MarketplaceErrors.InvalidOrderDescription },
        { "phone-in-description", MarketplaceErrors.OrderHasContact },
    };

    [Theory]
    [MemberData(nameof(WhatCanBeWrong))]
    public async Task WhatDoesNotFit_IsRefused_AndNothingIsKept(string what, Error error)
    {
        var good = _world.AnOrder();
        if (what == "category-off")
        {
            _world.Catalog.Categories[0].IsActive = false;
        }

        var bad = what switch
        {
            "service-off" => good with { Service = "electrical-off" },
            "service-missing" => good with { Service = null },
            "no-answers" => good with { Answers = null },
            "common-unanswered" => good with { Answers = [good.Answers![0], null] },
            "past-day" => good with { Date = new DateOnly(2026, 12, 27) },
            "no-timing" => good with { Timing = null },
            "unknown-period" => good with { Period = "night" },
            "postal-code" => good with { PostalCode = "123" },
            "no-number" => good with { Number = null },
            "short-description" => good with { Description = "  Chuveiro " },
            "no-description" => good with { Description = null },
            "phone-in-description" => good with { Description = "Me chama no (47) 90000-0000." },
            "long-description" => good with { Description = new string('a', 501) },
            _ => good,
        };

        (await _world.Submit(bad, null, OrderWorld.Photo())).Error.Should().Be(error);

        _world.Orders.Items.Should().BeEmpty();
        _world.Storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task WhatCannotBeRead_OrHasNoId_IsRefused()
    {
        (await _world.Submit(null)).Error.Should().Be(MarketplaceErrors.InvalidOrderAnswers);
        (await _world.Submit(_world.AnOrder(Guid.Empty))).Error.Should().Be(MarketplaceErrors.InvalidOrderAnswers);
    }

    [Fact]
    public async Task APhoneInAnAnswer_IsRefusedToo()
    {
        _world.Ask("electrical-shower", ("Qual é a marca?", QuestionKind.Text, true, []));
        var order = _world.AnOrderOf("Qual é a marca?", "liga 47 90000-0000");

        (await _world.Submit(order)).Error.Should().Be(MarketplaceErrors.OrderHasContact);
        (await _world.Submit(_world.AnOrderOf("Qual é a marca?", "Lorenzetti 5500 W"))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ANewOrder_IsToldToTheProfessionals_OnceEvenIfItIsSentAgain()
    {
        var input = _world.AnOrder();

        await _world.Submit(input);
        await _world.Submit(input);
        await _world.Submit(_world.AnOrder() with { Description = "curta" });

        _world.Notices.NewOrders.Should().Equal((input.Id, _world.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task ACityThatIsNotServed_OrAPostalCodeNobodyKnows_IsRefused()
    {
        _world.PostalCodes.Address = OrderWorld.WholeCity;
        (await _world.Submit(_world.AnOrder())).Error.Should().Be(MarketplaceErrors.OrderCityNotServed);

        _world.PostalCodes.Address = null;
        (await _world.Submit(_world.AnOrder())).Error.Should().Be(MarketplaceErrors.PostalCodeUnavailable);

        _world.PostalCodes.Outcome = PostalCodeLookup.NotFound;
        (await _world.Submit(_world.AnOrder())).Error.Should().Be(MarketplaceErrors.PostalCodeNotFound);
    }

    [Fact]
    public async Task APostalCodeOfAWholeCity_UsesTheTypedStreet()
    {
        _world.PostalCodes.Address = OrderWorld.WholeCity;
        _world.Open(new Municipality(4208302, "Itapema", "SC"));

        var view = (await _world.Submit(_world.AnOrder() with { Street = "Rua 240", Neighborhood = "Meia Praia" })).Value;

        (view.Address.Street, view.Address.Neighborhood, view.Address.City).Should().Be(("Rua 240", "Meia Praia", "Itapema"));
    }

    [Fact]
    public async Task SendingTheSameOrderAgain_GivesTheSameOrder_NotAnother()
    {
        var input = _world.AnOrder();
        await _world.Submit(input, null, OrderWorld.Photo());

        var again = await _world.Submit(input with { Description = "Outra descrição qualquer." }, null, OrderWorld.Photo(), OrderWorld.Photo());

        again.Value.Photos.Should().Be(1);
        again.Value.Description.Should().Be("O chuveiro parou de esquentar.");
        _world.Orders.Items.Should().HaveCount(1);
        _world.Storage.Files.Should().HaveCount(1);

        (await _world.Submit(input, Guid.NewGuid())).Error.Should().Be(MarketplaceErrors.OrderNotFound, "o id é de outra pessoa");
    }

    [Fact]
    public async Task APerson_HasAtMostTenOpenOrders_AndCancellingMakesRoom()
    {
        for (var i = 0; i < Order.MaxOpenPerClient; i++)
        {
            (await _world.Submit(_world.AnOrder())).IsSuccess.Should().BeTrue();
        }

        (await _world.Submit(_world.AnOrder())).Error.Should().Be(MarketplaceErrors.TooManyOpenOrders);
        (await _world.Submit(_world.AnOrder(), Guid.NewGuid())).IsSuccess.Should().BeTrue("o limite é de cada pessoa");

        await _world.Cancel(_world.Orders.Items[0].Id);
        (await _world.Submit(_world.AnOrder())).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ThePhotos_AreKeptWithoutThePlaceTheyWereTaken()
    {
        var secret = "GPS -26.9194,-49.0661";
        var photo = JpegFile.SquareWithMetadata(secret, 1600);
        Encoding.ASCII.GetString(photo).Should().Contain(secret);

        await _world.Submit(_world.AnOrder(), null, photo);

        Encoding.ASCII.GetString(_world.Storage.Files.Values.Single()).Should().NotContain(secret);
    }

    [Fact]
    public async Task TooManyPhotos_OrOneThatIsNotAPhoto_IsRefused()
    {
        var six = Enumerable.Range(0, 6).Select(_ => OrderWorld.Photo()).ToArray();
        (await _world.Submit(_world.AnOrder(), null, six)).Error.Should().Be(MarketplaceErrors.InvalidOrderPhotos);
        (await _world.Submit(_world.AnOrder(), null, OrderWorld.Photo(), Photos.Png())).Error.Should().Be(MarketplaceErrors.InvalidOrderPhotos);
        (await _world.Submit(_world.AnOrder(), null, new byte[OrderPhoto.MaxBytes + 1])).Error.Should().Be(MarketplaceErrors.InvalidOrderPhotos);

        _world.Storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task IfTheDatabaseFails_ThePhotosThatWereUploadedAreErased()
    {
        _world.Orders.FailOnAdd = true;

        var act = () => _world.Submit(_world.AnOrder(), null, OrderWorld.Photo(), OrderWorld.Photo());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _world.Storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Cancelling_ClosesTheOrder_AndSendsThePhotosToBeErased_Once()
    {
        var id = (await _world.Submit(_world.AnOrder(), null, OrderWorld.Photo())).Value.Id;
        var key = _world.Orders.Photos.Single().StorageKey;
        _world.Clock.Advance(TimeSpan.FromHours(1));

        var cancelled = (await _world.Cancel(id)).Value;

        (cancelled.Status, cancelled.Photos, cancelled.CancelledAt).Should().Be(("cancelled", 0, _world.Clock.GetUtcNow()));
        (await _world.Discards.ListPending(10, default)).Should().Equal(key);

        _world.Clock.Advance(TimeSpan.FromHours(1));
        (await _world.Cancel(id)).Value.CancelledAt.Should().Be(cancelled.CancelledAt, "repetir não muda nada");
        (await _world.Discards.ListPending(10, default)).Should().HaveCount(1);
    }

    [Fact]
    public async Task TheOrderOfAnotherPerson_DoesNotExist()
    {
        var id = (await _world.Submit(_world.AnOrder(), null, OrderWorld.Photo())).Value.Id;
        var stranger = Guid.NewGuid();

        (await _world.Cancel(id, stranger)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await new GetOrderHandler(_world.Orders).Handle(new GetOrderQuery(stranger, id), default)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await _world.OpenPhoto(id, 1, stranger)).Error.Should().Be(MarketplaceErrors.OrderNotFound);
        (await new ListOrdersHandler(_world.Orders, new InMemoryProposals(_world.Orders), _world.Clock).Handle(new ListOrdersQuery(stranger), default)).Value.Should().BeEmpty();
        _world.Orders.Items.Single().Status.Should().Be(OrderStatus.Open);
    }

    [Fact]
    public async Task TheListAndTheOrder_ComeAsTheyWereSent()
    {
        var sent = (await _world.Submit(_world.AnOrder(), null, OrderWorld.Photo())).Value;

        (await new GetOrderHandler(_world.Orders).Handle(new GetOrderQuery(OrderWorld.Client, sent.Id), default)).Value.Should().BeEquivalentTo(sent);
        var line = (await new ListOrdersHandler(_world.Orders, new InMemoryProposals(_world.Orders), _world.Clock).Handle(new ListOrdersQuery(OrderWorld.Client), default)).Value.Should().ContainSingle().Subject;
        line.Should().Be(new OrderSummaryView(sent.Id, "open", sent.Service, "Centro", "Blumenau", "SC", sent.Schedule, 0, sent.CreatedAt));
    }

    [Fact]
    public async Task APhoto_OpensByItsPosition_AndSaysSoWhenItIsNotThere()
    {
        var id = (await _world.Submit(_world.AnOrder(), null, OrderWorld.Photo())).Value.Id;

        var photo = (await _world.OpenPhoto(id, 1)).Value;
        photo.ContentType.Should().Be("image/jpeg");
        await photo.Content.DisposeAsync();
        (await _world.OpenPhoto(id, 2)).Error.Should().Be(MarketplaceErrors.OrderPhotoUnavailable);

        _world.Storage.Files.Clear();
        (await _world.OpenPhoto(id, 1)).Error.Should().Be(MarketplaceErrors.OrderPhotoUnavailable);
        _world.Sink.Entries.Should().Contain(entry => entry.EventId == 5004);
    }

    [Fact]
    public async Task TheQuestionsOfAService_AreItsOwnAndTheCommonOnes_OnlyIfItIsOn()
    {
        var handler = new GetServiceQuestionsHandler(_world.Catalog);

        var questions = (await handler.Handle(new GetServiceQuestionsQuery("electrical-shower"), default)).Value;

        questions.Own.Select(question => (question.Text, question.Kind, question.Required)).Should().Equal(("O que você precisa?", "one", true), ("Quantos?", "number", false));
        questions.Common.Select(question => question.Text).Should().Equal("Como é o imóvel?");
        (await handler.Handle(new GetServiceQuestionsQuery("electrical-off"), default)).Error.Should().Be(MarketplaceErrors.ServiceNotFound);
        (await handler.Handle(new GetServiceQuestionsQuery(null), default)).Value.Own.Should().BeEmpty();
    }

    [Theory]
    [InlineData("soon")]
    [InlineData("flexible")]
    public async Task WithoutADay_TheScheduleIsOnlyTheChoice(string timing)
        => (await _world.Submit(_world.AnOrder() with { Timing = timing })).Value.Schedule.Should().Be(new OrderScheduleView(timing, null, null));

    [Fact]
    public async Task TheSameQuestionAnsweredTwice_KeepsTheFirst()
    {
        var order = _world.AnOrder();
        var repeated = order with { Answers = [.. order.Answers!, new AnswerInput(order.Answers![0]!.QuestionId, ["Instalar"])] };

        (await _world.Submit(repeated)).Value.Answers[0].Values.Should().Equal("Trocar");
    }
}
