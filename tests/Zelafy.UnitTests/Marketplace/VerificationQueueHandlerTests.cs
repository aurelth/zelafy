using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Features.ListVerificationQueue;
using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>A lista do painel do Admin: o que há em cada aba, em que ordem, com que nomes.</summary>
public class VerificationQueueHandlerTests
{
    private static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    private readonly VerificationWorld _world = new(withProfile: false);

    private readonly DateTimeOffset _start = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private ProfessionalProfile Person(string name, string short_, string service = "cleaning", Guid? photoId = null)
    {
        var id = Guid.NewGuid();
        var profile = ProfessionalProfile.Create(id, [service], ["blumenau", "itajai"], "Sobre.", TestCatalog.Options, _start).Value;
        _world.Profiles.Items.Add(profile);
        _world.Directory.Cards[id] = new UserCard(id, name, short_, "(47) 9****-1234", photoId);
        return profile;
    }

    private ProfessionalProfile InReview(string name, string short_, TimeSpan after)
    {
        var profile = Person(name, short_);
        profile.Submit(AllFour, _start + after).IsSuccess.Should().BeTrue();
        return profile;
    }

    [Fact]
    public async Task WithoutAStatus_TheQueueShowsWhatWaitsForReview_OldestFirst()
    {
        var newest = InReview("Rafael Pereira", "Rafael P.", TimeSpan.FromHours(30));
        var oldest = InReview("Carlos Dias", "Carlos D.", TimeSpan.FromHours(1));
        var middle = InReview("Thiago Alves", "Thiago A.", TimeSpan.FromHours(10));

        var result = await _world.Queue();

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(item => item.UserId).Should().Equal(oldest.UserId, middle.UserId, newest.UserId);
        result.Value.Items.Select(item => item.ShortName).Should().Equal("Carlos D.", "Thiago A.", "Rafael P.");
    }

    [Fact]
    public async Task EachRow_SaysWhichPhotoToShow_OrNoneWhenThePersonHasNoPhotoOrIsUnknown()
    {
        var photoId = Guid.NewGuid();
        var withPhoto = Person("Carlos Dias", "Carlos D.", photoId: photoId);
        var without = Person("Thiago Alves", "Thiago A.");
        var unknown = Person("Quem Sumiu", "Quem S.");
        _world.Directory.Cards.Remove(unknown.UserId);
        foreach (var profile in new[] { withPhoto, without, unknown })
        {
            profile.Submit(AllFour, _start).IsSuccess.Should().BeTrue();
        }

        var items = (await _world.Queue()).Value.Items.ToDictionary(item => item.UserId, item => item.PhotoId);

        items[withPhoto.UserId].Should().Be(photoId);
        items[without.UserId].Should().BeNull();
        items[unknown.UserId].Should().BeNull();
    }

    [Fact]
    public async Task TheTabNumbers_CountEveryStateAtOnce_RegardlessOfTheTabShown()
    {
        InReview("A Um", "A U.", TimeSpan.FromHours(1));
        InReview("B Dois", "B D.", TimeSpan.FromHours(2));
        var approved = InReview("C Tres", "C T.", TimeSpan.FromHours(3));
        approved.Approve(VerificationWorld.ReviewerId, _start.AddDays(1));
        var adjusting = InReview("D Quatro", "D Q.", TimeSpan.FromHours(4));
        adjusting.RequestAdjustment(VerificationWorld.ReviewerId, "Motivo.", _start.AddDays(1));
        Person("E Cinco", "E C.");

        var inReview = (await _world.Queue("in-review")).Value;
        var verified = (await _world.Queue("approved")).Value;

        inReview.Counts.Should().Be(new VerificationCountsView(InReview: 2, Approved: 1, NeedsAdjustment: 1));
        verified.Counts.Should().Be(inReview.Counts);
    }

    [Fact]
    public async Task APersonWhoDidNotSendTheDocuments_NeverAppearsInAnyList()
    {
        var incomplete = Person("Quem Falta", "Quem F.");

        foreach (var status in new[] { "in-review", "approved", "needs-adjustment" })
        {
            (await _world.Queue(status)).Value.Items.Select(item => item.UserId).Should().NotContain(incomplete.UserId);
        }

        (await _world.Queue()).Value.Counts.Should().Be(new VerificationCountsView(0, 0, 0));
    }

    [Fact]
    public async Task TheVerifiedTab_ShowsTheMostRecentDecisionFirst()
    {
        var first = InReview("Joana Ramos", "Joana R.", TimeSpan.FromHours(1));
        var second = InReview("Paulo Hass", "Paulo H.", TimeSpan.FromHours(2));
        first.Approve(VerificationWorld.ReviewerId, _start.AddDays(1));
        second.Approve(VerificationWorld.ReviewerId, _start.AddDays(2));

        var result = await _world.Queue("approved");

        result.Value.Items.Select(item => item.UserId).Should().Equal(second.UserId, first.UserId);
        result.Value.Items.Should().OnlyContain(item => item.ReviewedAt != null);
    }

    [Fact]
    public async Task TheAdjustmentTab_ShowsOnlyWhatNeedsAdjustment_MostRecentFirst()
    {
        var older = InReview("Elisa Maia", "Elisa M.", TimeSpan.FromHours(1));
        var newer = InReview("Marina Souza", "Marina S.", TimeSpan.FromHours(2));
        older.RequestAdjustment(VerificationWorld.ReviewerId, "Motivo.", _start.AddDays(1));
        newer.RequestAdjustment(VerificationWorld.ReviewerId, "Motivo.", _start.AddDays(2));
        InReview("Na Fila", "Na F.", TimeSpan.FromHours(3));

        var result = await _world.Queue("needs-adjustment");

        result.Value.Items.Select(item => item.UserId).Should().Equal(newer.UserId, older.UserId);
    }

    [Fact]
    public async Task EachRow_CarriesTheServicesTheCitiesAndTheTimes_ButNoPhoneNorDocument()
    {
        var profile = InReview("Carlos Dias", "Carlos D.", TimeSpan.FromHours(1));

        var item = (await _world.Queue()).Value.Items.Single();

        item.UserId.Should().Be(profile.UserId);
        item.Services.Should().Equal("cleaning");
        item.Cities.Should().Equal("blumenau", "itajai");
        item.SubmittedAt.Should().Be(_start.AddHours(1));
        item.ReviewedAt.Should().BeNull();
        typeof(VerificationQueueItem).GetProperties().Select(property => property.Name)
            .Should().NotContain(["MaskedPhone", "Phone", "FullName", "Documents"], "a lista mostra o mínimo: o resto é do cadastro aberto");
    }

    [Fact]
    public async Task TheNames_ComeFromTheDirectory_InOneAsk()
    {
        InReview("Carlos Dias", "Carlos D.", TimeSpan.FromHours(1));
        InReview("Thiago Alves", "Thiago A.", TimeSpan.FromHours(2));

        await _world.Queue();

        _world.Directory.Asked.Should().ContainSingle().Which.Should().HaveCount(2);
    }

    [Fact]
    public async Task APersonTheDirectoryDoesNotKnow_AppearsWithAPlaceholderName_NotAnError()
    {
        var profile = InReview("Sumida", "Sumida X.", TimeSpan.FromHours(1));
        _world.Directory.Cards.Remove(profile.UserId);

        var result = await _world.Queue();

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Single().ShortName.Should().Be("Sem nome");
    }

    [Fact]
    public async Task TheListHasACeiling_ButTheNumbersStayExact()
    {
        for (var index = 0; index < 105; index++)
        {
            InReview($"Pessoa {index}", $"Pessoa {index}", TimeSpan.FromMinutes(index));
        }

        var result = await _world.Queue();

        result.Value.Items.Should().HaveCount(100);
        result.Value.Counts.InReview.Should().Be(105);
        _world.Profiles.Listed.Should().Equal((VerificationStatus.InReview, 100));
        result.Value.Items[0].SubmittedAt.Should().Be(_start, "os 100 primeiros são os que esperam há mais tempo");
    }

    [Fact]
    public async Task AnEmptyQueue_IsAnEmptyListWithZeroes_NotAnError()
    {
        var result = await _world.Queue();

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Counts.Should().Be(new VerificationCountsView(0, 0, 0));
    }

    [Theory]
    [InlineData("incomplete")]
    [InlineData("In-Review")]
    [InlineData("pending")]
    [InlineData("1")]
    public async Task AnUnknownStatus_IsAValidationError_AndTheStatusOfMissingDocumentsIsNotOneOfThem(string status)
    {
        var result = await _world.Queue(status);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidVerificationStatus);
        result.Error.Type.Should().Be(Zelafy.SharedKernel.Results.ErrorType.Validation);
        _world.Profiles.Listed.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, VerificationStatus.InReview)]
    [InlineData("", VerificationStatus.InReview)]
    [InlineData("in-review", VerificationStatus.InReview)]
    [InlineData("approved", VerificationStatus.Approved)]
    [InlineData("needs-adjustment", VerificationStatus.NeedsAdjustment)]
    public async Task EachStatusCode_AsksForTheRightState(string? code, VerificationStatus expected)
    {
        await _world.Queue(code);

        _world.Profiles.Listed.Should().ContainSingle().Which.Status.Should().Be(expected);
    }
}
