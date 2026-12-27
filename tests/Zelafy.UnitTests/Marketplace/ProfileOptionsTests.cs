using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

public class ProfileOptionsTests
{
    private static readonly ProfileOptions Options = new(
        [new("installation", true), new("cleaning", true), new("pruning", false), new("painting", false)],
        [new("blumenau", true), new("brusque-sc", false), new("itajai", true)]);

    [Fact]
    public void TheChoice_ComesInTheOrderOfTheCatalog_AndWithoutRepetition()
    {
        Options.ChooseServices(["cleaning", "installation", "cleaning"], []).Value.Should().Equal("installation", "cleaning");
        Options.ChooseCities(["itajai", "blumenau", "itajai"], []).Value.Should().Equal("blumenau", "itajai");
    }

    [Fact]
    public void WhatThePersonHadAndTheTeamTurnedOff_StaysStored_EvenWithoutBeingAskedFor()
    {
        // A tela não mostra o que está desligado: a pessoa não teria como marcar de novo.
        Options.ChooseServices(["cleaning"], ["installation", "pruning"]).Value.Should().Equal("cleaning", "pruning");
        Options.ChooseCities(["itajai"], ["brusque-sc"]).Value.Should().Equal("brusque-sc", "itajai");
    }

    [Fact]
    public void WhatThePersonTookOff_LeavesTheProfile_WhenItIsStillOnTheScreen()
    {
        Options.ChooseServices(["cleaning"], ["installation", "cleaning"]).Value.Should().Equal("cleaning");
    }

    [Fact]
    public void SomethingTurnedOffWhileThePersonWasChoosing_IsLeftAside_AndTheRestIsSaved()
    {
        Options.ChooseServices(["cleaning", "painting"], []).Value.Should().Equal("cleaning");
    }

    public static TheoryData<string?[]?> BadChoices => new()
    {
        { null },
        { Array.Empty<string?>() },
        { new string?[] { null } },
        { new string?[] { "" } },
        { new string?[] { "unknown" } },
        { new string?[] { "installation", "blumenau", "unknown" } },
        { new string?[] { "Installation", "Blumenau" } },
        { new string?[] { " installation", " blumenau" } },
        { new string?[] { "installation", "blumenau", null } },
        { new string?[] { "pruning" } },
        { new string?[] { "brusque-sc" } },
    };

    [Theory]
    [MemberData(nameof(BadChoices))]
    public void AChoiceWithoutAnythingOn_OrWithAnUnknownCode_IsRefusedWithTheErrorOfEachList(string?[]? requested)
    {
        Options.ChooseServices(requested, ["pruning"]).Error.Should().Be(MarketplaceErrors.InvalidServices);
        Options.ChooseCities(requested, ["brusque-sc"]).Error.Should().Be(MarketplaceErrors.InvalidCities);
    }

    [Fact]
    public void TheErrorCodes_AreStableAndOfTheRightKind()
    {
        MarketplaceErrors.InvalidServices.Code.Should().Be("marketplace.services.invalid");
        MarketplaceErrors.InvalidCities.Code.Should().Be("marketplace.cities.invalid");
        MarketplaceErrors.InvalidAbout.Code.Should().Be("marketplace.about.invalid");
        MarketplaceErrors.ProfessionalProfileNotFound.Code.Should().Be("marketplace.professional_profile.not_found");
        MarketplaceErrors.InvalidServices.Type.Should().Be(ErrorType.Validation);
        MarketplaceErrors.InvalidCities.Type.Should().Be(ErrorType.Validation);
        MarketplaceErrors.InvalidAbout.Type.Should().Be(ErrorType.Validation);
        MarketplaceErrors.ProfessionalProfileNotFound.Type.Should().Be(ErrorType.NotFound);
    }
}
