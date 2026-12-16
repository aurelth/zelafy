using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

public class CatalogTests
{
    [Fact]
    public void TheServices_AreTheSixOfTheHome_WithStableCodesInTheScreenOrder()
    {
        // Estes códigos são o contrato com o front-end e com o que já está gravado: mudar um exige migrar os dados.
        OfferedServices.All.Should().Equal(
            "air-conditioning",
            "general-repairs",
            "cleaning",
            "electrical",
            "plumbing",
            "painting");
    }

    [Fact]
    public void TheCities_AreTheSixOfTheLaunch_WithStableCodesInTheScreenOrder()
    {
        ServedCities.All.Should().Equal(
            "blumenau",
            "florianopolis",
            "balneario-camboriu",
            "itapema",
            "joinville",
            "itajai");
    }

    [Theory]
    [InlineData(nameof(OfferedServices))]
    [InlineData(nameof(ServedCities))]
    public void TheCodes_AreLowercaseAsciiWithHyphensAndWithoutRepetition(string catalog)
    {
        var codes = catalog == nameof(OfferedServices) ? OfferedServices.All : ServedCities.All;

        codes.Should().OnlyHaveUniqueItems();
        codes.All(IsStable).Should().BeTrue();
    }

    private static bool IsStable(string code)
        => code.All(c => c is >= 'a' and <= 'z' || c == '-') && !code.StartsWith('-') && !code.EndsWith('-');

    [Fact]
    public void ChoosingServices_KeepsTheOrderOfTheList_NotTheOrderOfTheClick()
    {
        var result = OfferedServices.Choose(["painting", "air-conditioning", "electrical"]);

        result.Value.Should().Equal("air-conditioning", "electrical", "painting");
    }

    [Fact]
    public void ChoosingCities_DropsRepetitions()
    {
        var result = ServedCities.Choose(["itajai", "blumenau", "itajai"]);

        result.Value.Should().Equal("blumenau", "itajai");
    }

    [Fact]
    public void ChoosingEverything_IsAllowed()
    {
        OfferedServices.Choose(OfferedServices.All).Value.Should().Equal(OfferedServices.All);
        ServedCities.Choose(ServedCities.All).Value.Should().Equal(ServedCities.All);
    }

    public static TheoryData<string?[]?> BadChoices => new()
    {
        { null },
        { Array.Empty<string?>() },
        { new string?[] { null } },
        { new string?[] { "" } },
        { new string?[] { "unknown" } },
        { new string?[] { "blumenau", "unknown" } },
        { new string?[] { "Blumenau" } },
        { new string?[] { " blumenau" } },
        { new string?[] { "blumenau " } },
        { new string?[] { "air-conditioning", null } },
    };

    [Theory]
    [MemberData(nameof(BadChoices))]
    public void AChoiceThatIsEmptyOrHasAnUnknownCode_IsRefusedWithTheErrorOfEachList(string?[]? requested)
    {
        // Nenhuma lista aceita o que não tem de si: "blumenau" não é serviço e "air-conditioning" não é cidade.
        var services = OfferedServices.Choose(requested);
        var cities = ServedCities.Choose(requested);

        services.IsFailure.Should().BeTrue();
        services.Error.Should().Be(MarketplaceErrors.InvalidServices);
        cities.IsFailure.Should().BeTrue();
        cities.Error.Should().Be(MarketplaceErrors.InvalidCities);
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
