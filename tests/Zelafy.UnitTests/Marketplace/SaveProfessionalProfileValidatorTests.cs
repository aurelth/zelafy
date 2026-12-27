using FluentValidation.Results;
using Zelafy.Marketplace.Application.Features.SaveProfessionalProfile;

namespace Zelafy.UnitTests.Marketplace;

public class SaveProfessionalProfileValidatorTests
{
    private static SaveProfessionalProfileCommand Command(
        string?[]? services = null,
        string?[]? cities = null,
        string about = "8 anos de experiência.")
        => new(Guid.NewGuid(), services ?? ["air-conditioning"], cities ?? ["blumenau"], about);

    private static ValidationResult Validate(SaveProfessionalProfileCommand command)
        => new SaveProfessionalProfileValidator(TestCatalog.Loaded()).ValidateAsync(command).GetAwaiter().GetResult();

    private static ValidationFailure Single(ValidationResult result) => result.Errors.Should().ContainSingle().Subject;

    [Fact]
    public void AnAnswerWithEverythingRight_Passes()
    {
        Validate(Command()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void TheAboutText_CanBeEmptyOrTheWholeLimit()
    {
        Validate(Command(about: "")).IsValid.Should().BeTrue();
        Validate(Command(about: new string('a', 300))).IsValid.Should().BeTrue();
    }

    [Fact]
    public void EverythingChosen_Passes()
    {
        Validate(Command(
            services: [.. TestCatalog.ServiceCodes],
            cities: [.. TestCatalog.CityCodes])).IsValid.Should().BeTrue();
    }

    public static TheoryData<string[]> BadServicesData => new()
    {
        { Array.Empty<string>() },
        { new[] { "unknown" } },
        { new[] { "Cleaning" } },
        { new[] { "cleaning", "blumenau" } },
    };

    public static TheoryData<string[]> BadCitiesData => new()
    {
        { Array.Empty<string>() },
        { new[] { "unknown" } },
        { new[] { "Blumenau" } },
        { new[] { "blumenau", "cleaning" } },
    };

    [Theory]
    [MemberData(nameof(BadServicesData))]
    public void BadServices_AreRefusedOnTheServicesField_WithAStableCode(string[] services)
    {
        var failure = Single(Validate(Command(services: services)));

        failure.PropertyName.Should().Be("Services");
        failure.ErrorCode.Should().Be("marketplace.services.invalid");
        failure.ErrorMessage.Should().Be("Escolha pelo menos um dos serviços da lista.");
    }

    [Theory]
    [MemberData(nameof(BadCitiesData))]
    public void BadCities_AreRefusedOnTheCitiesField_WithAStableCode(string[] cities)
    {
        var failure = Single(Validate(Command(cities: cities)));

        failure.PropertyName.Should().Be("Cities");
        failure.ErrorCode.Should().Be("marketplace.cities.invalid");
        failure.ErrorMessage.Should().Be("Escolha pelo menos uma das cidades da lista.");
    }

    [Fact]
    public void AnAboutTextOverTheLimit_IsRefusedOnTheAboutField_WithAStableCode()
    {
        var failure = Single(Validate(Command(about: new string('a', 301))));

        failure.PropertyName.Should().Be("About");
        failure.ErrorCode.Should().Be("marketplace.about.invalid");
        failure.ErrorMessage.Should().Be("Escreva até 300 caracteres, só com texto.");
    }

    [Fact]
    public void EachWrongField_HasItsOwnFailure_SoTheScreenCanShowEachWhereItBelongs()
    {
        var result = Validate(Command(services: [], cities: [], about: new string('a', 301)));

        result.Errors.Select(failure => failure.PropertyName).Should().BeEquivalentTo("Services", "Cities", "About");
    }
}
