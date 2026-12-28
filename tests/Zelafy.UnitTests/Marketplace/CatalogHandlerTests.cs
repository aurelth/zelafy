using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.Marketplace.Application.Features.GetAdminCatalog;
using Zelafy.Marketplace.Application.Features.GetPublicCatalog;
using Zelafy.Marketplace.Application.Features.ManageCategories;
using Zelafy.Marketplace.Application.Features.ManageCities;
using Zelafy.Marketplace.Application.Features.ManageServices;
using Zelafy.Marketplace.Application.Features.SaveCommonQuestions;
using Zelafy.Marketplace.Application.Features.SearchMunicipalities;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Infrastructure.Cities;

namespace Zelafy.UnitTests.Marketplace;

public class CatalogHandlerTests
{
    private static readonly IbgeMunicipalityDirectory Directory = new();

    private static InMemoryCatalog AWorld()
    {
        var world = new InMemoryCatalog();
        world.Categories.Add(TestCatalog.ACategory("cleaning", active: true, position: 1, name: "Limpeza"));
        world.Categories.Add(TestCatalog.ACategory("garden", active: false, position: 2, name: "Jardinagem"));
        world.Services.Add(TestCatalog.AService("cleaning-home", "cleaning", active: true, position: 1, name: "Residencial"));
        world.Services.Add(TestCatalog.AService("cleaning-glass", "cleaning", active: false, position: 2, name: "Vidros"));
        world.Cities.Add(ServedCity.Add(new Municipality(4202404, "Blumenau", "SC"), []).Value);
        return world;
    }

    private static QuestionInput Question(string text, string? kind = "one", Guid? id = null) => new(id, text, kind, true, ["Sim", "Não"]);

    [Fact]
    public async Task ThePublicCatalog_ShowsOnlyWhatIsOn()
    {
        var world = AWorld();
        world.Cities.Add(ServedCity.Add(new Municipality(4202909, "Brusque", "SC"), world.Cities).Value);
        world.Cities[0].SetActive(true);

        var view = (await new GetPublicCatalogHandler(world).Handle(new GetPublicCatalogQuery(), default)).Value;

        var category = view.Categories.Should().ContainSingle().Subject;
        category.Code.Should().Be("cleaning");
        category.Services.Should().Equal(new PublicServiceView("cleaning-home", "Residencial"));
        view.Cities.Should().Equal(new PublicCityView("blumenau-sc", "Blumenau", "SC"));
    }

    [Fact]
    public async Task TheAdminCatalog_ShowsEverything_WithTheQuestionsAndHowManyProfessionals()
    {
        var world = AWorld();
        world.Usage = new CatalogUsage(new Dictionary<string, int> { ["cleaning"] = 3 }, new Dictionary<string, int> { ["blumenau-sc"] = 2 }, new Dictionary<int, int> { [4202404] = 5 });
        await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("cleaning-home", "Residencial", [Question("Tem elevador?")]), default);
        await new SaveCommonQuestionsHandler(world).Handle(new SaveCommonQuestionsCommand([Question("Como é o imóvel?", "many")]), default);

        var view = (await new GetAdminCatalogHandler(world).Handle(new GetAdminCatalogQuery(), default)).Value;

        view.Categories.Select(category => (category.Code, category.Active, category.Professionals)).Should().Equal(("cleaning", true, 3), ("garden", false, 0));
        view.Categories[0].Services.Select(service => (service.Code, service.Active)).Should().Equal(("cleaning-home", true), ("cleaning-glass", false));
        var own = view.Categories[0].Services[0].Questions.Should().ContainSingle().Subject;
        (own.Text, own.Kind, own.Required).Should().Be(("Tem elevador?", "one", true));
        own.Options.Should().Equal("Sim", "Não");
        view.CommonQuestions.Should().ContainSingle().Which.Kind.Should().Be("many");
        view.Cities.Should().Equal(new AdminCityView("blumenau-sc", "Blumenau", "SC", false, 2, 5, "Zelafy: chegamos a Blumenau! Abra zelafy.com para pedir seus orcamentos."));
    }

    [Fact]
    public async Task EveryChange_WaitsItsTurnFirst_AndAnswersTheCatalogAsItBecame()
    {
        var world = AWorld();

        var view = (await new CreateCategoryHandler(world).Handle(new CreateCategoryCommand("Chaveiro", "Chaves.", "lock"), default)).Value;

        world.Calls.Should().Equal("lock", "save");
        view.Categories.Select(category => category.Name).Should().Equal("Limpeza", "Jardinagem", "Chaveiro");
    }

    [Fact]
    public async Task ACategory_IsEditedMovedAndTurnedOff()
    {
        var world = AWorld();

        (await new UpdateCategoryHandler(world).Handle(new UpdateCategoryCommand("garden", "Paisagismo", "Frase.", "leaf"), default)).IsSuccess.Should().BeTrue();
        (await new MoveCategoryHandler(world).Handle(new MoveCategoryCommand("garden", 1), default)).IsSuccess.Should().BeTrue();
        var view = (await new SetCategoryActiveHandler(world).Handle(new SetCategoryActiveCommand("cleaning", false), default)).Value;

        view.Categories.Select(category => (category.Name, category.Active)).Should().Equal(("Paisagismo", false), ("Limpeza", false));
    }

    [Fact]
    public async Task AFailure_WritesNothing()
    {
        var world = AWorld();

        var result = await new SetCategoryActiveHandler(world).Handle(new SetCategoryActiveCommand("garden", true), default);

        result.Error.Should().Be(MarketplaceErrors.CategoryNeedsActiveService);
        world.Calls.Should().Equal("lock");
    }

    [Fact]
    public async Task ANewService_IsSavedBeforeItsQuestions_AndTurnedOnLater()
    {
        var world = AWorld();

        var created = (await new CreateServiceHandler(world).Handle(
            new CreateServiceCommand("garden", "Poda", [Question("O que vai podar?"), Question("Quantas?", "number")]), default)).Value;
        world.Calls.Should().Equal("lock", "save", "questions");
        var service = created.Categories[1].Services.Should().ContainSingle().Subject;
        (service.Code, service.Active).Should().Be(("garden-poda", false));
        service.Questions.Select(question => question.Kind).Should().Equal("one", "number");

        var on = (await new SetServiceActiveHandler(world).Handle(new SetServiceActiveCommand("garden-poda", true), default)).Value;
        on.Categories[1].Services[0].Active.Should().BeTrue();
    }

    [Fact]
    public async Task ABadQuestion_KeepsTheServiceFromBeingCreatedOrRenamed()
    {
        var world = AWorld();

        (await new CreateServiceHandler(world).Handle(new CreateServiceCommand("garden", "Poda", [Question("x")]), default))
            .Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        (await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("cleaning-home", "Outro", [Question("Tipo?", "slider")]), default))
            .Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        (await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("cleaning-home", "Outro", [null]), default))
            .Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        (await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("cleaning-home", "Outro", [Question("Tipo?", null)]), default))
            .Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        (await new CreateServiceHandler(world).Handle(new CreateServiceCommand("nowhere", "Poda", []), default))
            .Error.Should().Be(MarketplaceErrors.CategoryNotFound);
        (await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("nowhere", "Poda", []), default))
            .Error.Should().Be(MarketplaceErrors.ServiceNotFound);
        (await new SaveCommonQuestionsHandler(world).Handle(new SaveCommonQuestionsCommand([Question("x")]), default))
            .Error.Should().Be(MarketplaceErrors.InvalidQuestions);

        world.Calls.Should().NotContain(["save", "questions"]);
    }

    [Fact]
    public async Task EditingAQuestion_KeepsItsId_AndDoesNotTouchTheOtherLists()
    {
        var world = AWorld();
        await new UpdateServiceHandler(world).Handle(new UpdateServiceCommand("cleaning-home", "Residencial", [Question("Tem elevador?")]), default);
        await new SaveCommonQuestionsHandler(world).Handle(new SaveCommonQuestionsCommand([Question("Como é o imóvel?")]), default);
        var own = world.Questions.Single(question => question.ServiceCode is not null).Id;
        var common = world.Questions.Single(question => question.ServiceCode is null).Id;

        await new UpdateServiceHandler(world).Handle(
            new UpdateServiceCommand("cleaning-home", "Residencial", [Question("Tem elevador de serviço?", id: own), Question("Roubada?", id: common)]), default);

        world.Questions.Where(question => question.ServiceCode is not null).Select(question => question.Id).Should().Contain(own).And.NotContain(common);
        world.Questions.Single(question => question.ServiceCode is null).Text.Should().Be("Como é o imóvel?");
        (await new SaveCommonQuestionsHandler(world).Handle(new SaveCommonQuestionsCommand(null), default)).Value.CommonQuestions.Should().BeEmpty();
    }

    [Fact]
    public async Task ACity_IsAddedOff_TurnedOn_AndRefusedTwice()
    {
        var world = AWorld();

        var added = (await new AddCityHandler(world, Directory).Handle(new AddCityCommand(4202909), default)).Value;
        added.Cities.Select(city => (city.Code, city.Active)).Should().Equal(("blumenau-sc", false), ("brusque-sc", false));

        var on = (await new SetCityActiveHandler(world).Handle(new SetCityActiveCommand("brusque-sc", true), default)).Value;
        on.Cities[1].Active.Should().BeTrue();

        (await new AddCityHandler(world, Directory).Handle(new AddCityCommand(4202909), default)).Error.Should().Be(MarketplaceErrors.CityAlreadyServed);
        (await new AddCityHandler(world, Directory).Handle(new AddCityCommand(1), default)).Error.Should().Be(MarketplaceErrors.InvalidMunicipality);
        (await new SetCityActiveHandler(world).Handle(new SetCityActiveCommand("nowhere", true), default)).Error.Should().Be(MarketplaceErrors.CityNotFound);
    }

    private static async Task<IReadOnlyList<MunicipalityView>> Search(InMemoryCatalog world, string? term)
        => (await new SearchMunicipalitiesHandler(Directory, world).Handle(new SearchMunicipalitiesQuery(term), default)).Value;

    [Fact]
    public async Task TheSearch_LeavesOutTheCitiesAlreadyOnTheList()
    {
        var world = AWorld();

        (await Search(world, "blumenau")).Should().BeEmpty();
        (await Search(world, "sao jose sc")).Select(city => $"{city.Name}, {city.State}").Should().StartWith("São José, SC");
        (await Search(world, "são")).Should().HaveCount(8);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" b ")]
    [InlineData("!!")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901")]
    public async Task WithoutEnoughToLookFor_TheSearchAnswersEmpty(string? term)
    {
        (await Search(AWorld(), term)).Should().BeEmpty();
    }

    [Fact]
    public void TheListOfTheIbge_IsWhole_AndEveryNameFitsTheColumn()
    {
        Directory.Find(4202404).Should().Be(new Municipality(4202404, "Blumenau", "SC"));
        Directory.Find(3550308).Should().Be(new Municipality(3550308, "São Paulo", "SP"));
        Directory.Find(0).Should().BeNull();

        var all = new[] { "a", "e", "i", "o", "u" }.SelectMany(vowel => Directory.Search(vowel, 10_000)).Distinct().ToList();
        all.Should().HaveCount(5571);
        all.Should().OnlyContain(city => city.Name.Length <= ServedCity.MaxNameLength && city.State.Length == 2);
    }

    [Fact]
    public void TheSearch_PutsFirstTheNamesThatStartWithTheText()
    {
        var found = Directory.Search("palho", 3);

        found[0].Should().Be(new Municipality(4211900, "Palhoça", "SC"));
        Directory.Search("joinville", 1).Single().Name.Should().Be("Joinville");
        var wrong = () => Directory.Search("x", 0);
        wrong.Should().Throw<ArgumentOutOfRangeException>();
    }
}
