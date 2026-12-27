using Zelafy.Marketplace.Domain;

namespace Zelafy.UnitTests.Marketplace;

public class ProfessionalProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static ProfessionalProfile AProfile(string about = "8 anos de experiência.")
        => ProfessionalProfile.Create(UserId, ["electrical", "air-conditioning"], ["itajai", "blumenau"], about, TestCatalog.Options, Now).Value;

    [Fact]
    public void ANewProfile_KeepsWhatWasChosen_InTheOrderOfTheLists()
    {
        var profile = AProfile();

        profile.UserId.Should().Be(UserId);
        profile.Services.Should().Equal("air-conditioning", "electrical");
        profile.Cities.Should().Equal("blumenau", "itajai");
        profile.About.Should().Be("8 anos de experiência.");
        profile.CreatedAt.Should().Be(Now);
        profile.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public void TheAboutText_IsOptional_AndStoredEmpty()
    {
        ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Now).Value.About.Should().BeEmpty();
    }

    [Fact]
    public void TheAboutText_IsStoredNormalized()
    {
        var profile = ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], "  Limpo bem.\r\nPontual.  ", TestCatalog.Options, Now);

        profile.Value.About.Should().Be("Limpo bem.\nPontual.");
    }

    [Fact]
    public void WithoutServices_TheProfileIsNotCreated()
    {
        var result = ProfessionalProfile.Create(UserId, [], ["blumenau"], null, TestCatalog.Options, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidServices);
    }

    [Fact]
    public void WithoutCities_TheProfileIsNotCreated()
    {
        var result = ProfessionalProfile.Create(UserId, ["cleaning"], null, null, TestCatalog.Options, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidCities);
    }

    [Fact]
    public void AnAboutTextOverTheLimit_MakesTheProfileInvalid()
    {
        var result = ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], new string('a', 301), TestCatalog.Options, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidAbout);
    }

    [Fact]
    public void WhenSeveralThingsAreWrong_TheServicesAreReportedFirst()
    {
        var result = ProfessionalProfile.Create(UserId, [], [], new string('a', 301), TestCatalog.Options, Now);

        result.Error.Should().Be(MarketplaceErrors.InvalidServices);
    }

    [Fact]
    public void AProfileNeedsAPerson()
    {
        var act = () => ProfessionalProfile.Create(Guid.Empty, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Replacing_ChangesEverythingAtOnce_AndMovesOnlyTheUpdateInstant()
    {
        var profile = AProfile();
        var later = Now.AddDays(2);

        var result = profile.Replace(["painting"], ["joinville", "itapema"], "Pintura e acabamento.", TestCatalog.Options, later);

        result.IsSuccess.Should().BeTrue();
        profile.Services.Should().Equal(["painting"], "o serviço tirado da lista sai do perfil");
        profile.Cities.Should().Equal("itapema", "joinville");
        profile.About.Should().Be("Pintura e acabamento.");
        profile.UpdatedAt.Should().Be(later);
        profile.CreatedAt.Should().Be(Now);
        profile.UserId.Should().Be(UserId);
    }

    [Fact]
    public void Replacing_WithAnEmptyAbout_ClearsTheText()
    {
        var profile = AProfile("Texto antigo.");

        profile.Replace(["cleaning"], ["blumenau"], "", TestCatalog.Options, Now.AddDays(1)).IsSuccess.Should().BeTrue();

        profile.About.Should().BeEmpty();
    }

    [Fact]
    public void Replacing_WithSomethingInvalid_ChangesNothing()
    {
        var profile = AProfile();

        var result = profile.Replace(["cleaning"], ["nowhere"], "Outro texto.", TestCatalog.Options, Now.AddDays(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MarketplaceErrors.InvalidCities);
        profile.Services.Should().Equal("air-conditioning", "electrical");
        profile.Cities.Should().Equal("blumenau", "itajai");
        profile.About.Should().Be("8 anos de experiência.");
        profile.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public void TheListsTheProfileShows_CannotBeChangedFromOutside()
    {
        var profile = AProfile();

        var services = (IList<string>)profile.Services;
        var act = () => services.Add("cleaning");

        act.Should().Throw<NotSupportedException>();
        profile.Services.Should().Equal("air-conditioning", "electrical");
    }

    [Fact]
    public void WhatWasPassedIn_IsCopied_SoChangingTheOriginalDoesNotChangeTheProfile()
    {
        var services = new List<string?> { "cleaning" };
        var profile = ProfessionalProfile.Create(UserId, services, ["blumenau"], null, TestCatalog.Options, Now).Value;

        services.Add("painting");

        profile.Services.Should().Equal("cleaning");
    }
}
