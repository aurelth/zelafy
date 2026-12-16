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
        await profiles.Add(ProfessionalProfile.Create(userId, ["plumbing", "cleaning"], ["itajai"], "Encanador há 10 anos.", Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles).Handle(new GetProfessionalProfileQuery(userId), default);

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
        await profiles.Add(ProfessionalProfile.Create(Guid.NewGuid(), ["cleaning"], ["itajai"], null, Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles).Handle(new GetProfessionalProfileQuery(Guid.NewGuid()), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.ProfessionalProfileNotFound);
    }

    [Fact]
    public async Task NeverShowsTheProfileOfAnotherPerson()
    {
        var profiles = new InMemoryProfiles(new CallLog());
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        await profiles.Add(ProfessionalProfile.Create(theirs, ["painting"], ["joinville"], "Não é meu.", Now).Value, default);
        await profiles.Add(ProfessionalProfile.Create(mine, ["cleaning"], ["itajai"], "É meu.", Now).Value, default);

        var result = await new GetProfessionalProfileHandler(profiles).Handle(new GetProfessionalProfileQuery(mine), default);

        result.Value.About.Should().Be("É meu.");
    }
}
