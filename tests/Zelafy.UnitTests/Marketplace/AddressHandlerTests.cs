using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.FindAddress;
using Zelafy.Marketplace.Application.Features.WaitingList;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Infrastructure.Cities;
using Zelafy.SharedKernel.PostalCodes;

namespace Zelafy.UnitTests.Marketplace;

public class AddressHandlerTests
{
    private static readonly IbgeMunicipalityDirectory Municipalities = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    private const int Blumenau = 4202404;
    private const int Chapeco = 4204202;

    private readonly InMemoryCatalog _catalog = new();
    private readonly PostalCodesStub _postalCodes = new();
    private readonly InMemoryWaitingList _waitingList = new();

    public AddressHandlerTests()
    {
        _catalog.Cities.Add(ServedCity.Add(new Municipality(Blumenau, "Blumenau", "SC"), []).Value);
        _catalog.Cities[0].SetActive(true);
    }

    private Task<Zelafy.SharedKernel.Results.Result<AddressView>> Find(string? postalCode)
        => new FindAddressHandler(_postalCodes, Municipalities, _catalog).Handle(new FindAddressQuery(postalCode), default);

    private JoinWaitingListHandler Join() => new(Municipalities, _catalog, _waitingList, new MovableClock(Now));

    [Theory]
    [InlineData("89010100")]
    [InlineData(" 89010-100 ")]
    public async Task ThePostalCode_BecomesTheAddress_AndSaysIfTheCityIsServed(string typed)
    {
        _postalCodes.Address = new PostalCodeAddress("89010100", "Rua de Teste", "Centro", "BLUMENAU", "SC", null);

        var found = await Find(typed);

        found.Value.Should().Be(new AddressView("89010100", "Rua de Teste", "Centro", "Blumenau", "SC", Blumenau, true));
        _postalCodes.Asked.Should().Equal("89010100");
    }

    [Fact]
    public async Task ACityThatIsOff_OrNotOnTheList_IsNotServed()
    {
        _postalCodes.Address = new PostalCodeAddress("89801000", null, null, "Chapecó", "SC", Chapeco);
        (await Find("89801000")).Value.Served.Should().BeFalse();

        _catalog.Cities[0].SetActive(false);
        _postalCodes.Address = new PostalCodeAddress("89010100", null, null, "Blumenau", "SC", Blumenau);
        (await Find("89010100")).Value.Served.Should().BeFalse();
    }

    [Fact]
    public async Task TheCodeOfTheIbge_WinsOverTheName_AndTheNameIsUsedWithoutIt()
    {
        _postalCodes.Address = new PostalCodeAddress("89801000", null, null, "Chapeco (antigo)", "SC", Chapeco);
        (await Find("89801000")).Value.City.Should().Be("Chapecó");

        _postalCodes.Address = new PostalCodeAddress("89610000", null, null, "Herval D´Oeste", "SC", null);
        (await Find("89610000")).Value.City.Should().Be("Herval d'Oeste");
    }

    [Fact]
    public async Task ACityWithTheSameNameInAnotherState_IsAnotherCity()
    {
        _postalCodes.Address = new PostalCodeAddress("95290000", null, null, "Bom Jesus", "RS", null);

        (await Find("95290000")).Value.State.Should().Be("RS");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("8901010")]
    [InlineData("890101000")]
    [InlineData("8901-0100")]
    [InlineData("abcdefgh")]
    [InlineData("８９０１０１００")]
    public async Task WhatIsNotAPostalCode_IsRefusedWithoutAskingAnyone(string? typed)
    {
        (await Find(typed)).Error.Should().Be(MarketplaceErrors.InvalidPostalCode);

        _postalCodes.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task NotExistingAndNotAnswering_AreDifferentErrors()
    {
        _postalCodes.Outcome = PostalCodeLookup.NotFound;
        (await Find("99999999")).Error.Should().Be(MarketplaceErrors.PostalCodeNotFound);

        _postalCodes.Outcome = PostalCodeLookup.Unavailable;
        (await Find("99999999")).Error.Should().Be(MarketplaceErrors.PostalCodeUnavailable);
    }

    [Fact]
    public async Task ACityTheIbgeDoesNotKnow_IsNoUse()
    {
        _postalCodes.Address = new PostalCodeAddress("89010100", null, null, "Cidade Inventada", "SC", null);

        (await Find("89010100")).Error.Should().Be(MarketplaceErrors.PostalCodeUnavailable);
    }

    [Fact]
    public async Task JoiningTheWaitingList_KeepsWhoWhichCityAndWhen()
    {
        var person = Guid.NewGuid();

        var joined = await Join().Handle(new JoinWaitingListCommand(person, Chapeco), default);

        joined.Value.Should().Be(new WaitingListView(Chapeco, "Chapecó", "SC", Served: false, Joined: true));
        var entry = _waitingList.Entries.Should().ContainSingle().Subject;
        (entry.UserId, entry.IbgeCode, entry.CreatedAt).Should().Be((person, Chapeco, Now));
    }

    [Fact]
    public async Task ACityAlreadyServed_HasNoWaitingList_ButOneTurnedOffHas()
    {
        (await Join().Handle(new JoinWaitingListCommand(Guid.NewGuid(), Blumenau), default)).Error.Should().Be(MarketplaceErrors.CityAlreadyOpen);
        _waitingList.Entries.Should().BeEmpty();

        _catalog.Cities[0].SetActive(false);
        (await Join().Handle(new JoinWaitingListCommand(Guid.NewGuid(), Blumenau), default)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task TheSituation_IsOfThatPersonInThatCity()
    {
        var person = Guid.NewGuid();
        await Join().Handle(new JoinWaitingListCommand(person, Chapeco), default);
        var handler = new GetWaitingListHandler(Municipalities, _catalog, _waitingList);

        (await handler.Handle(new GetWaitingListQuery(person, Chapeco), default)).Value.Joined.Should().BeTrue();
        (await handler.Handle(new GetWaitingListQuery(Guid.NewGuid(), Chapeco), default)).Value.Joined.Should().BeFalse();
        (await handler.Handle(new GetWaitingListQuery(person, Blumenau), default)).Value.Should().Be(new WaitingListView(Blumenau, "Blumenau", "SC", Served: true, Joined: false));
    }

    [Fact]
    public async Task ACityThatDoesNotExist_IsNotFound()
    {
        (await Join().Handle(new JoinWaitingListCommand(Guid.NewGuid(), 1), default)).Error.Should().Be(MarketplaceErrors.CityNotFound);
        (await new GetWaitingListHandler(Municipalities, _catalog, _waitingList).Handle(new GetWaitingListQuery(Guid.NewGuid(), 1), default))
            .Error.Should().Be(MarketplaceErrors.CityNotFound);
    }

    private sealed class PostalCodesStub : IPostalCodeDirectory
    {
        public PostalCodeAddress? Address { get; set; }

        public PostalCodeLookup Outcome { get; set; } = PostalCodeLookup.Unavailable;

        public List<string> Asked { get; } = [];

        public Task<PostalCodeLookup> Find(string postalCode, Func<PostalCodeAddress, bool> isUsable, CancellationToken cancellationToken)
        {
            Asked.Add(postalCode);
            return Task.FromResult(Address is not null && isUsable(Address) ? PostalCodeLookup.Found(Address) : Outcome);
        }
    }

    private sealed class InMemoryWaitingList : IWaitingListRepository
    {
        public List<WaitingListEntry> Entries { get; } = [];

        public Task<bool> Contains(Guid userId, int ibgeCode, CancellationToken cancellationToken)
            => Task.FromResult(Entries.Any(entry => entry.UserId == userId && entry.IbgeCode == ibgeCode));

        public Task Add(WaitingListEntry entry, CancellationToken cancellationToken)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
