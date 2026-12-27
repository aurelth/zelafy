using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class GetProfessionalProfileHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShowsTheProfileOfThePersonWhoAsks()
    {
        var profiles = new InMemoryProfiles(new CallLog());
        var userId = Guid.NewGuid();
        await profiles.Add(ProfessionalProfile.Create(userId, ["plumbing", "cleaning"], ["itajai"], "Encanador há 10 anos.", TestCatalog.Options, Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles, new InMemoryDocuments(new CallLog()), TestCatalog.Loaded()).Handle(new GetProfessionalProfileQuery(userId), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Services.Should().Equal("cleaning", "plumbing");
        result.Value.Cities.Should().Equal("itajai");
        result.Value.About.Should().Be("Encanador há 10 anos.");
        result.Value.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public async Task SomeoneWhoHasNotFilledItIn_GetsNotFound()
    {
        var profiles = new InMemoryProfiles(new CallLog());
        await profiles.Add(ProfessionalProfile.Create(Guid.NewGuid(), ["cleaning"], ["itajai"], null, TestCatalog.Options, Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles, new InMemoryDocuments(new CallLog()), TestCatalog.Loaded()).Handle(new GetProfessionalProfileQuery(Guid.NewGuid()), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.ProfessionalProfileNotFound);
    }

    [Fact]
    public async Task NeverShowsTheProfileOfAnotherPerson()
    {
        var profiles = new InMemoryProfiles(new CallLog());
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        await profiles.Add(ProfessionalProfile.Create(theirs, ["painting"], ["joinville"], "Não é meu.", TestCatalog.Options, Now).Value, default);
        await profiles.Add(ProfessionalProfile.Create(mine, ["cleaning"], ["itajai"], "É meu.", TestCatalog.Options, Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles, new InMemoryDocuments(new CallLog()), TestCatalog.Loaded()).Handle(new GetProfessionalProfileQuery(mine), default);

        result.Value.About.Should().Be("É meu.");
    }

    [Fact]
    public async Task ShowsTheVerificationWithTheDocumentsInTheOrderOfTheScreen()
    {
        var world = new VerificationWorld();
        await world.Upload("proof-of-address", fileName: "conta-de-luz.png");
        await world.Upload("id-front", fileName: "rg.jpg");

        var result = await new GetProfessionalProfileHandler(world.Profiles, world.Documents, TestCatalog.Loaded())
            .Handle(new GetProfessionalProfileQuery(VerificationWorld.UserId), default);

        result.Value.Verification.Status.Should().Be("incomplete");
        result.Value.Verification.Note.Should().BeEmpty();
        result.Value.Verification.Documents.Select(item => item.Type).Should().Equal("id-front", "proof-of-address");
        result.Value.Verification.Documents.Select(item => item.FileName).Should().Equal("rg.jpg", "conta-de-luz.png");
    }

    [Theory]
    [InlineData("in-review", null)]
    [InlineData("approved", null)]
    [InlineData("needs-adjustment", "A selfie ficou escura.")]
    public async Task ShowsEachStateOfTheVerification_WithTheNoteOnlyWhenThereIsOne(string state, string? note)
    {
        var world = new VerificationWorld();
        await world.UploadAll();
        world.Profile.Submit(VerificationWorld.AllFour, world.Clock.GetUtcNow());
        if (state == "approved")
        {
            world.Profile.Approve(VerificationWorld.ReviewerId, world.Clock.GetUtcNow());
        }
        else if (state == "needs-adjustment")
        {
            world.Profile.RequestAdjustment(VerificationWorld.ReviewerId, note, world.Clock.GetUtcNow());
        }

        var result = await new GetProfessionalProfileHandler(world.Profiles, world.Documents, TestCatalog.Loaded())
            .Handle(new GetProfessionalProfileQuery(VerificationWorld.UserId), default);

        result.Value.Verification.Status.Should().Be(state);
        result.Value.Verification.Note.Should().Be(note ?? string.Empty);
        result.Value.Verification.Documents.Should().HaveCount(4);
    }

    [Fact]
    public async Task NeverShowsTheDocumentsOfAnotherPerson()
    {
        var world = new VerificationWorld();
        var other = Guid.NewGuid();
        world.Profiles.Items.Add(ProfessionalProfile.Create(other, ["cleaning"], ["itajai"], null, TestCatalog.Options, world.Clock.GetUtcNow()).Value);
        await world.Upload("selfie", userId: other);

        var result = await new GetProfessionalProfileHandler(world.Profiles, world.Documents, TestCatalog.Loaded())
            .Handle(new GetProfessionalProfileQuery(VerificationWorld.UserId), default);

        result.Value.Verification.Documents.Should().BeEmpty();
    }
}
