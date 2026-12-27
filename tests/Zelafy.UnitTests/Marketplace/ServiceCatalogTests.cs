using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

public class ServiceCatalogTests
{
    private static ServiceCatalog ACatalog() => new(
        [
            TestCatalog.ACategory("painting", active: true, position: 3, name: "Pintura"),
            TestCatalog.ACategory("cleaning", active: true, position: 1, name: "Limpeza"),
            TestCatalog.ACategory("garden", active: false, position: 2, name: "Jardinagem"),
        ],
        [
            TestCatalog.AService("cleaning-b", "cleaning", active: false, position: 2, name: "Pós-obra"),
            TestCatalog.AService("cleaning-a", "cleaning", active: true, position: 1, name: "Residencial"),
            TestCatalog.AService("painting-a", "painting", active: true, name: "Paredes"),
            TestCatalog.AService("garden-a", "garden", active: false, name: "Poda"),
        ]);

    private static ServiceCategory Category(ServiceCatalog catalog, string code) => catalog.Categories.Single(category => category.Code == code);

    private static CatalogService Service(ServiceCatalog catalog, string code)
        => catalog.Categories.SelectMany(catalog.ServicesOf).Single(service => service.Code == code);

    [Fact]
    public void TheCatalog_IsReadInTheOrderOfTheHome_WhateverTheOrderItCameIn()
    {
        var catalog = ACatalog();

        catalog.Categories.Select(category => category.Code).Should().Equal("cleaning", "garden", "painting");
        catalog.ServicesOf(Category(catalog, "cleaning")).Select(service => service.Code).Should().Equal("cleaning-a", "cleaning-b");
        catalog.ServiceOptions.Should().Equal(
            new CatalogOption("cleaning-a", true),
            new CatalogOption("cleaning-b", false),
            new CatalogOption("garden-a", false),
            new CatalogOption("painting-a", true));
        catalog.NewItems.Should().BeEmpty();
        catalog.ChangedItems.Should().BeEmpty();
    }

    [Fact]
    public void AServiceIsOffered_OnlyWithItsCategoryOnToo()
    {
        var catalog = ACatalog();

        catalog.SetCategoryActive("painting", false).IsSuccess.Should().BeTrue();

        catalog.IsOffered(Service(catalog, "painting-a")).Should().BeFalse();
        Service(catalog, "painting-a").IsActive.Should().BeTrue("desligar a categoria não mexe nos serviços: eles voltam como estavam");
    }

    [Fact]
    public void ANewCategory_IsBornOff_AtTheEnd_WithACodeFromItsName()
    {
        var catalog = ACatalog();

        var created = catalog.AddCategory("  Chaveiro   24 horas ", " Abertura e cópia de chaves. ", "lock").Value;

        created.Code.Should().Be("chaveiro-24-horas");
        created.Name.Should().Be("Chaveiro 24 horas");
        created.Description.Should().Be("Abertura e cópia de chaves.");
        created.Icon.Should().Be("lock");
        created.IsActive.Should().BeFalse();
        created.Position.Should().Be(4);
        catalog.NewItems.Should().Equal(created);
    }

    [Theory]
    [InlineData("L", "Descrição.", "leaf", "marketplace.category.name_invalid")]
    [InlineData(null, "Descrição.", "leaf", "marketplace.category.name_invalid")]
    [InlineData("---", "Descrição.", "leaf", "marketplace.category.name_invalid")]
    [InlineData("Duas\nlinhas", "Descrição.", "leaf", "marketplace.category.name_invalid")]
    [InlineData("Chaveiro", "", "leaf", "marketplace.category.description_invalid")]
    [InlineData("Chaveiro", "Descrição.", "rocket", "marketplace.category.icon_invalid")]
    [InlineData("Chaveiro", "Descrição.", null, "marketplace.category.icon_invalid")]
    [InlineData("Jardinágem", "Descrição.", "leaf", "marketplace.category.name_taken")]
    [InlineData("LIMPEZA!", "Descrição.", "leaf", "marketplace.category.name_taken")]
    public void ACategoryThatDoesNotServe_IsRefused_AndNothingIsCreated(string? name, string? description, string? icon, string code)
    {
        var catalog = ACatalog();

        catalog.AddCategory(name, description, icon).Error.Code.Should().Be(code);

        catalog.NewItems.Should().BeEmpty();
        catalog.Categories.Should().HaveCount(3);
    }

    [Fact]
    public void TheLimitsOfTheTexts_AreExact()
    {
        ServiceCategory.CheckDetails(new string('a', 60), new string('b', 140), "leaf").IsSuccess.Should().BeTrue();
        ServiceCategory.CheckDetails(new string('a', 61), "b", "leaf").Error.Should().Be(MarketplaceErrors.InvalidCategoryName);
        ServiceCategory.CheckDetails("aa", new string('b', 141), "leaf").Error.Should().Be(MarketplaceErrors.InvalidCategoryDescription);
        CatalogService.CheckName(new string('a', 60)).IsSuccess.Should().BeTrue();
        CatalogService.CheckName(new string('a', 61)).Error.Should().Be(MarketplaceErrors.InvalidServiceName);
    }

    [Fact]
    public void EditingACategory_KeepsTheCode_AndItCanKeepItsOwnName()
    {
        var catalog = ACatalog();

        catalog.EditCategory("cleaning", "Limpeza", "Outra frase.", "window").IsSuccess.Should().BeTrue();
        catalog.EditCategory("garden", "Paisagismo", "Outra frase.", "leaf").IsSuccess.Should().BeTrue();

        Category(catalog, "cleaning").Icon.Should().Be("window");
        Category(catalog, "garden").Name.Should().Be("Paisagismo");
        catalog.ChangedItems.Should().HaveCount(2);
        catalog.EditCategory("garden", "Limpeza", "x", "leaf").Error.Should().Be(MarketplaceErrors.CategoryNameTaken);
        catalog.EditCategory("nowhere", "Nome", "x", "leaf").Error.Should().Be(MarketplaceErrors.CategoryNotFound);
    }

    [Fact]
    public void ANameThatWasFreed_CanBeUsedAgain_WithAnotherCode()
    {
        var catalog = ACatalog();
        var first = catalog.AddCategory("Chaveiro", "Frase.", "lock").Value;
        catalog.EditCategory(first.Code, "Fechaduras", "Frase.", "lock");

        var second = catalog.AddCategory("Chaveiro", "Frase.", "lock").Value;
        catalog.EditCategory(second.Code, "Cadeados", "Frase.", "lock");
        var third = catalog.AddCategory("Chaveiro", "Frase.", "lock").Value;

        second.Code.Should().Be("chaveiro-2");
        third.Code.Should().Be("chaveiro-3");
    }

    [Theory]
    [InlineData("painting", 1, new[] { "painting", "cleaning", "garden" })]
    [InlineData("cleaning", 3, new[] { "garden", "painting", "cleaning" })]
    [InlineData("garden", 3, new[] { "cleaning", "painting", "garden" })]
    public void MovingACategory_PushesTheOthers_AndThePositionsStayInSequence(string code, int position, string[] expected)
    {
        var catalog = ACatalog();

        catalog.MoveCategory(code, position).IsSuccess.Should().BeTrue();

        catalog.Categories.Select(category => category.Code).Should().Equal(expected);
        catalog.Categories.Select(category => category.Position).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void MovingToWhereItIs_ChangesNothing_AndAPlaceThatDoesNotExistIsRefused()
    {
        var catalog = ACatalog();

        catalog.MoveCategory("garden", 2).IsSuccess.Should().BeTrue();
        catalog.MoveCategory("garden", 0).Error.Should().Be(MarketplaceErrors.InvalidCategoryPosition);
        catalog.MoveCategory("garden", 4).Error.Should().Be(MarketplaceErrors.InvalidCategoryPosition);
        catalog.MoveCategory("nowhere", 1).Error.Should().Be(MarketplaceErrors.CategoryNotFound);

        catalog.ChangedItems.Should().BeEmpty();
    }

    [Fact]
    public void ACategoryWithoutAServiceOn_CannotBeTurnedOn()
    {
        var catalog = ACatalog();

        catalog.SetCategoryActive("garden", true).Error.Should().Be(MarketplaceErrors.CategoryNeedsActiveService);
        catalog.ChangedItems.Should().BeEmpty();

        catalog.SetServiceActive("garden-a", true).IsSuccess.Should().BeTrue();
        catalog.SetCategoryActive("garden", true).IsSuccess.Should().BeTrue();
        catalog.IsOffered(Service(catalog, "garden-a")).Should().BeTrue();
    }

    [Fact]
    public void TurningOffTheLastServiceOn_TurnsTheCategoryOffToo_AndTurningItOnAgainDoesNot()
    {
        var catalog = ACatalog();

        catalog.SetServiceActive("cleaning-a", false).IsSuccess.Should().BeTrue();

        Category(catalog, "cleaning").IsActive.Should().BeFalse();
        catalog.ChangedItems.Should().HaveCount(2);

        catalog.SetServiceActive("cleaning-a", true);
        Category(catalog, "cleaning").IsActive.Should().BeFalse("quem liga a categoria é o Admin");
    }

    [Fact]
    public void TurningOffAServiceWithAnotherOn_LeavesTheCategoryOn()
    {
        var catalog = ACatalog();
        catalog.SetServiceActive("cleaning-b", true);

        catalog.SetServiceActive("cleaning-a", false);

        Category(catalog, "cleaning").IsActive.Should().BeTrue();
    }

    [Fact]
    public void ANewService_IsBornOff_AtTheEndOfItsCategory_WithTheCategoryInTheCode()
    {
        var catalog = ACatalog();

        var created = catalog.AddService("cleaning", " Vidros e janelas ").Value;

        created.Code.Should().Be("cleaning-vidros-e-janelas");
        created.CategoryCode.Should().Be("cleaning");
        created.Name.Should().Be("Vidros e janelas");
        created.IsActive.Should().BeFalse();
        created.Position.Should().Be(3);
        catalog.NewItems.Should().Equal(created);
    }

    [Fact]
    public void TheNameOfAService_IsUniqueInsideTheCategory_AndFreeInTheOthers()
    {
        var catalog = ACatalog();

        catalog.AddService("cleaning", "pos-obra").Error.Should().Be(MarketplaceErrors.ServiceNameTaken);
        catalog.AddService("painting", "Pós-obra").IsSuccess.Should().BeTrue();
        catalog.AddService("cleaning", "x").Error.Should().Be(MarketplaceErrors.InvalidServiceName);
        catalog.AddService("nowhere", "Nome").Error.Should().Be(MarketplaceErrors.CategoryNotFound);
    }

    [Fact]
    public void RenamingAService_KeepsTheCode()
    {
        var catalog = ACatalog();

        catalog.RenameService("cleaning-a", "Casa e apartamento").IsSuccess.Should().BeTrue();
        catalog.RenameService("cleaning-a", "Casa e Apartamento").IsSuccess.Should().BeTrue("o próprio nome não conta como repetido");

        Service(catalog, "cleaning-a").Name.Should().Be("Casa e Apartamento");
        catalog.RenameService("cleaning-a", "Pós-obra").Error.Should().Be(MarketplaceErrors.ServiceNameTaken);
        catalog.RenameService("cleaning-a", " ").Error.Should().Be(MarketplaceErrors.InvalidServiceName);
        catalog.RenameService("nowhere", "Nome").Error.Should().Be(MarketplaceErrors.ServiceNotFound);
        catalog.SetServiceActive("nowhere", true).Error.Should().Be(MarketplaceErrors.ServiceNotFound);
        catalog.SetCategoryActive("nowhere", true).Error.Should().Be(MarketplaceErrors.CategoryNotFound);
    }

    [Theory]
    [InlineData("Instalação", "instalacao")]
    [InlineData("  Tomadas & interruptores!! ", "tomadas-interruptores")]
    [InlineData("São José, SC", "sao-jose-sc")]
    [InlineData("Pau D'Arco", "pau-d-arco")]
    [InlineData("修理", "")]
    public void TheSlug_HasOnlyPlainLettersNumbersAndHyphens(string name, string expected)
    {
        CatalogCodes.SlugOf(name).Should().Be(expected);
    }

    [Fact]
    public void ACode_NeverPassesTheSizeOfTheColumn()
    {
        var catalog = ACatalog();
        var category = catalog.AddCategory(new string('a', 60), "Frase.", "leaf").Value;

        for (var number = 0; number < 12; number++)
        {
            var service = catalog.AddService(category.Code, new string('b', 60)).Value;
            service.Code.Length.Should().BeLessThanOrEqualTo(CatalogCodes.MaxLength);
            catalog.RenameService(service.Code, $"Livre {number}").IsSuccess.Should().BeTrue();
        }

        catalog.AddCategory("修理工", "Frase.", "leaf").Value.Code.Should().Be("item");
    }

    [Fact]
    public void ACity_IsBornOff_WithTheStateInTheCode_AndEntersOnlyOnce()
    {
        var brusque = new Municipality(4202909, "Brusque", "SC");
        var first = ServedCity.Add(brusque, []).Value;

        first.Code.Should().Be("brusque-sc");
        first.IbgeCode.Should().Be(4202909);
        first.IsActive.Should().BeFalse();
        first.Position.Should().Be(1);
        ServedCity.Add(brusque, [first]).Error.Should().Be(MarketplaceErrors.CityAlreadyServed);
        ServedCity.Add(new Municipality(1, "Gaspar", "SC"), [first]).Value.Position.Should().Be(2);
    }

    [Fact]
    public void TheErrors_AreOfTheRightKind()
    {
        MarketplaceErrors.CategoryNameTaken.Type.Should().Be(ErrorType.Conflict);
        MarketplaceErrors.ServiceNameTaken.Type.Should().Be(ErrorType.Conflict);
        MarketplaceErrors.CategoryNeedsActiveService.Type.Should().Be(ErrorType.Conflict);
        MarketplaceErrors.CityAlreadyServed.Type.Should().Be(ErrorType.Conflict);
        MarketplaceErrors.CategoryNotFound.Type.Should().Be(ErrorType.NotFound);
        MarketplaceErrors.InvalidQuestions.Type.Should().Be(ErrorType.Validation);
    }
}
