using Zelafy.Identity.Domain;
using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

public class SaveProfessionalProfileHandlerTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private sealed class World
    {
        public World()
        {
            Profiles = new InMemoryProfiles(Log);
            Documents = new InMemoryDocuments(Log);
            Roles = new FakeRoleGrants(Log);
        }

        public CallLog Log { get; } = new();

        public MovableClock Clock { get; } = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

        public InMemoryProfiles Profiles { get; }

        public InMemoryDocuments Documents { get; }

        public FakeRoleGrants Roles { get; }

        public InMemoryCatalog Catalog { get; } = TestCatalog.Loaded();

        public Task<Result<ProfessionalProfileView>> Save(
            string?[]? services = null,
            string?[]? cities = null,
            string about = "8 anos de experiência.",
            Guid? userId = null)
        {
            var handler = new SaveProfessionalProfileHandler(Roles, Profiles, Documents, Catalog, Clock);
            var command = new SaveProfessionalProfileCommand(
                userId ?? UserId,
                services ?? ["air-conditioning", "electrical"],
                cities ?? ["blumenau"],
                about);
            return handler.Handle(command, default);
        }
    }

    [Fact]
    public async Task TheFirstTime_ThePersonBecomesAProfessionalAndTheProfileIsCreated()
    {
        var world = new World();

        var result = await world.Save();

        result.IsSuccess.Should().BeTrue();
        world.Roles.Asked.Should().Equal(UserId);
        var created = world.Profiles.Added.Should().ContainSingle().Subject;
        created.UserId.Should().Be(UserId);
        created.Services.Should().Equal("air-conditioning", "electrical");
        created.Cities.Should().Equal("blumenau");
        created.About.Should().Be("8 anos de experiência.");
        created.CreatedAt.Should().Be(world.Clock.GetUtcNow());
        world.Profiles.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task TheAnswer_IsTheProfileAsItWasSaved()
    {
        var world = new World();

        var view = (await world.Save(services: ["painting", "cleaning"], cities: ["itajai", "joinville"], about: "  Pinto bem.  ")).Value;

        view.Services.Should().Equal("cleaning", "painting");
        view.Cities.Should().Equal("joinville", "itajai");
        view.About.Should().Be("Pinto bem.");
        view.UpdatedAt.Should().Be(world.Clock.GetUtcNow());
    }

    [Fact]
    public async Task TheRole_IsAskedFirst_BeforeTheProfileIsReadOrWritten()
    {
        var world = new World();

        await world.Save();

        world.Log.Calls.Should().Equal(
            ["grant", "find", "add"],
            "o papel trava a pessoa no Identity: é isso que faz dois envios da mesma pessoa passarem um de cada vez");
    }

    [Fact]
    public async Task SavingAgain_ReplacesTheProfileInsteadOfCreatingAnother()
    {
        var world = new World();
        await world.Save();
        world.Clock.Advance(TimeSpan.FromDays(3));

        var result = await world.Save(services: ["painting"], cities: ["itapema", "joinville"], about: "");

        result.IsSuccess.Should().BeTrue();
        var profile = world.Profiles.Items.Should().ContainSingle().Subject;
        profile.Services.Should().Equal("painting");
        profile.Cities.Should().Equal("itapema", "joinville");
        profile.About.Should().BeEmpty();
        profile.UpdatedAt.Should().Be(world.Clock.GetUtcNow());
        profile.CreatedAt.Should().Be(world.Clock.GetUtcNow().AddDays(-3));
        world.Profiles.Added.Should().HaveCount(1);
        world.Profiles.Updated.Should().ContainSingle().Which.Should().BeSameAs(profile);
        world.Log.Calls.Should().Equal("grant", "find", "add", "grant", "find", "update", "list-documents");
        result.Value.Services.Should().Equal("painting");
    }

    [Fact]
    public async Task SavingTheSameThingTwice_StillAsksForTheRole_ItIsTheContractThatMakesItSafeToRepeat()
    {
        var world = new World();

        await world.Save();
        await world.Save();

        world.Roles.Asked.Should().Equal(UserId, UserId);
    }

    [Theory]
    [InlineData("identity.profile.incomplete")]
    [InlineData("identity.session.invalid")]
    public async Task IfTheRoleCannotBeGranted_ThatIsTheAnswer_AndNothingAboutTheProfileIsTouched(string code)
    {
        var world = new World();
        world.Roles.Outcome = code == "identity.session.invalid"
            ? Result.Failure(IdentityErrors.SessionInvalid)
            : Result.Failure(IdentityErrors.ProfileIncomplete);

        var result = await world.Save();

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(code);
        world.Log.Calls.Should().Equal("grant");
        world.Profiles.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task EachPerson_HasTheirOwnProfile()
    {
        var world = new World();
        var other = Guid.NewGuid();

        await world.Save(userId: UserId);
        await world.Save(services: ["painting"], userId: other);

        world.Profiles.Items.Should().HaveCount(2);
        world.Profiles.Items.Single(item => item.UserId == UserId).Services.Should().Equal("air-conditioning", "electrical");
        world.Profiles.Items.Single(item => item.UserId == other).Services.Should().Equal("painting");
        world.Roles.Asked.Should().Equal(UserId, other);
    }

    [Fact]
    public async Task WhenTheDomainRefusesTheChoice_NothingIsSaved()
    {
        // O validador do pipeline já barra isto; o handler confere de novo para não depender de quem o chama.
        var world = new World();

        var result = await world.Save(cities: ["nowhere"]);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidCities);
        world.Profiles.Added.Should().BeEmpty();
        world.Profiles.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenTheDomainRefusesAReplacement_TheOldProfileStaysAsItWas()
    {
        var world = new World();
        await world.Save();

        var result = await world.Save(services: ["nothing"]);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidServices);
        world.Profiles.Items.Single().Services.Should().Equal("air-conditioning", "electrical");
        world.Profiles.Updated.Should().BeEmpty();
    }

    [Fact]
    public async Task ANewProfile_StartsWithTheVerificationOpenAndEmpty()
    {
        var world = new World();

        var result = await world.Save();

        result.Value.Verification.Status.Should().Be("incomplete");
        result.Value.Verification.Note.Should().BeEmpty();
        result.Value.Verification.Documents.Should().BeEmpty();
    }

    [Fact]
    public async Task SavingTheProfileAgain_KeepsTheDocumentsAndTheStateOfTheVerification()
    {
        var world = new World();
        await world.Save();
        var profile = world.Profiles.Items.Single();
        foreach (var type in new[] { "id-front", "id-back", "selfie", "proof-of-address" })
        {
            world.Documents.Items.Add(VerificationDocument.Create(UserId, type, $"verification/x/{type}/1", "image/jpeg", 10, "foto.jpg", world.Clock.GetUtcNow()));
        }

        profile.Submit(["id-front", "id-back", "selfie", "proof-of-address"], world.Clock.GetUtcNow());

        var result = await world.Save(about: "Agora com outro texto.");

        result.Value.About.Should().Be("Agora com outro texto.");
        result.Value.Verification.Status.Should().Be("in-review");
        result.Value.Verification.Documents.Should().HaveCount(4);
        profile.Status.Should().Be(VerificationStatus.InReview);
    }
}
