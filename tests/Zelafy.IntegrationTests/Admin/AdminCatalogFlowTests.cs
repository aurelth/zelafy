using System.Net;
using System.Text.Json;
using Zelafy.IntegrationTests.Identity;
using Zelafy.IntegrationTests.Marketplace;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Admin;

/// <summary>
/// "Serviços e cidades" do painel, de ponta a ponta pela API e sobre um PostgreSQL de verdade: o que o Admin cria, liga e
/// desliga, o que o público passa a ver e o que acontece com quem já tinha escolhido. Os testes dividem um banco, então
/// cada um cria a sua categoria e não mexe na lista do lançamento sem desfazer.
/// </summary>
public class AdminCatalogFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string Root = "/api/admin/catalog";
    private const string PublicPath = "/api/marketplace/catalog";

    private static int _sequence;

    private async Task<SignedIn> AnAdmin()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        return person with { AccessToken = await AdminTestKit.GrantAdmin(fixture.Database, person.Client, person.UserId) };
    }

    private static string NewName(string prefix = "Categoria") => $"{prefix} {Interlocked.Increment(ref _sequence)}";

    private static object[] Questions(params string[] texts)
        => [.. texts.Select(text => new { text, kind = "one", required = true, options = new[] { "Sim", "Não" } })];

    private static async Task<JsonElement> Ok(Task<HttpResponseMessage> sending)
    {
        var response = await sending;
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        return await Json(response);
    }

    private static async Task Refused(Task<HttpResponseMessage> sending, HttpStatusCode status, string code)
    {
        var response = await sending;
        response.StatusCode.Should().Be(status);
        Code(await Json(response)).Should().Be(code);
    }

    private static JsonElement? Find(JsonElement list, string code)
        => list.EnumerateArray().Where(item => item.GetProperty("code").GetString() == code).Select(item => (JsonElement?)item).SingleOrDefault();

    private async Task<JsonElement> PublicCatalog() => await Ok(LoginClient.For(fixture.Factory).Get(PublicPath));

    /// <summary>Uma categoria nova com um serviço, os dois ligados; devolve os códigos.</summary>
    private static async Task<(string Category, string Service)> ACategoryOn(SignedIn admin)
    {
        var created = await Ok(admin.Client.Post($"{Root}/categories", new { name = NewName(), description = "Frase.", icon = "leaf" }, admin.AccessToken));
        var category = created.GetProperty("categories").EnumerateArray().Last().GetProperty("code").GetString()!;
        var withService = await Ok(admin.Client.Post($"{Root}/categories/{category}/services", new { name = "Poda", questions = Questions("O que vai podar?") }, admin.AccessToken));
        var service = Find(withService.GetProperty("categories"), category)!.Value.GetProperty("services")[0].GetProperty("code").GetString()!;
        await Ok(admin.Client.Put($"{Root}/services/{service}/active", new { active = true }, admin.AccessToken));
        await Ok(admin.Client.Put($"{Root}/categories/{category}/active", new { active = true }, admin.AccessToken));
        return (category, service);
    }

    [Fact]
    public async Task Anyone_SeesTheCatalogOfTheLaunch_WithoutALogin()
    {
        var catalog = await PublicCatalog();

        catalog.GetProperty("categories").EnumerateArray().Take(6).Select(item => item.GetProperty("name").GetString())
            .Should().Equal("Ar-condicionado", "Reparos gerais", "Limpeza", "Elétrica", "Hidráulica", "Pintura");
        var first = catalog.GetProperty("categories")[0];
        first.GetProperty("icon").GetString().Should().Be("air-conditioner");
        first.GetProperty("services").EnumerateArray().Select(item => item.GetProperty("name").GetString()).Should().Equal("Instalação", "Limpeza", "Manutenção");
        catalog.GetProperty("cities").EnumerateArray().Take(6).Select(item => $"{item.GetProperty("name")}, {item.GetProperty("state")}")
            .Should().Equal("Blumenau, SC", "Florianópolis, SC", "Balneário Camboriú, SC", "Itapema, SC", "Joinville, SC", "Itajaí, SC");
    }

    [Fact]
    public async Task OnlyAnAdmin_ReadsOrChangesTheCatalogOfThePanel()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);

        (await person.Client.Get(Root, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await person.Client.Post($"{Root}/categories", new { name = "Invasora", description = "x", icon = "leaf" }, person.AccessToken))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await person.Client.Put($"{Root}/categories/painting/active", new { active = false }, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await person.Client.Put($"{Root}/cities/blumenau/active", new { active = false })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fixture.Database.Scalar<long>("SELECT count(*) FROM marketplace.service_categories WHERE name = 'Invasora'")).Should().Be(0);
    }

    [Fact]
    public async Task ANewCategory_AppearsToThePublic_OnlyAfterItAndAServiceAreTurnedOn()
    {
        var admin = await AnAdmin();
        var name = NewName("Jardinagem");
        var created = await Ok(admin.Client.Post($"{Root}/categories", new { name, description = "Corte de grama e poda.", icon = "leaf" }, admin.AccessToken));
        var category = created.GetProperty("categories").EnumerateArray().Last();
        var code = category.GetProperty("code").GetString()!;
        category.GetProperty("active").GetBoolean().Should().BeFalse();
        category.GetProperty("professionals").GetInt32().Should().Be(0);

        await Refused(
            admin.Client.Put($"{Root}/categories/{code}/active", new { active = true }, admin.AccessToken),
            HttpStatusCode.Conflict,
            "marketplace.category.needs_active_service");

        var withService = await Ok(admin.Client.Post(
            $"{Root}/categories/{code}/services",
            new
            {
                name = "Corte de grama",
                questions = new object[]
                {
                    new { text = "Qual é a área, em m²?", kind = "number", required = false },
                    new { text = "O que mais?", kind = "many", required = true, options = new[] { "Poda", "Limpeza" } },
                },
            },
            admin.AccessToken));
        var service = Find(withService.GetProperty("categories"), code)!.Value.GetProperty("services")[0];
        service.GetProperty("questions").EnumerateArray().Select(item => (item.GetProperty("kind").GetString(), item.GetProperty("required").GetBoolean(), item.GetProperty("options").GetArrayLength()))
            .Should().Equal(("number", false, 0), ("many", true, 2));
        Find((await PublicCatalog()).GetProperty("categories"), code).Should().BeNull();

        await Ok(admin.Client.Put($"{Root}/services/{service.GetProperty("code")}/active", new { active = true }, admin.AccessToken));
        await Ok(admin.Client.Put($"{Root}/categories/{code}/active", new { active = true }, admin.AccessToken));

        var seen = Find((await PublicCatalog()).GetProperty("categories"), code)!.Value;
        seen.GetProperty("name").GetString().Should().Be(name);
        seen.GetProperty("services").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task EditingAService_KeepsTheIdsOfItsQuestions_AndDropsTheRemovedOnes()
    {
        var admin = await AnAdmin();
        var (category, service) = await ACategoryOn(admin);
        var before = await Ok(admin.Client.Put($"{Root}/services/{service}", new { name = "Poda", questions = Questions("Primeira?", "Segunda?") }, admin.AccessToken));
        var questions = Find(before.GetProperty("categories"), category)!.Value.GetProperty("services")[0].GetProperty("questions");
        var second = questions[1].GetProperty("id").GetGuid();

        var after = await Ok(admin.Client.Put(
            $"{Root}/services/{service}",
            new { name = "Poda de árvores", questions = new[] { new { id = second, text = "Segunda, editada?", kind = "text", required = true } } },
            admin.AccessToken));

        var saved = Find(after.GetProperty("categories"), category)!.Value.GetProperty("services")[0];
        saved.GetProperty("name").GetString().Should().Be("Poda de árvores");
        saved.GetProperty("code").GetString().Should().Be(service);
        var only = saved.GetProperty("questions").EnumerateArray().Should().ContainSingle().Subject;
        only.GetProperty("id").GetGuid().Should().Be(second);
        only.GetProperty("text").GetString().Should().Be("Segunda, editada?");
    }

    [Fact]
    public async Task WhatIsWrong_IsRefusedWithAStableCode_AndNothingIsLeftHalfDone()
    {
        var admin = await AnAdmin();
        var (category, service) = await ACategoryOn(admin);
        Task<HttpResponseMessage> Post(string path, object body) => admin.Client.Post(Root + path, body, admin.AccessToken);
        Task<HttpResponseMessage> Put(string path, object body) => admin.Client.Put(Root + path, body, admin.AccessToken);

        await Refused(Post("/categories", new { name = "", description = "x", icon = "leaf" }), HttpStatusCode.BadRequest, "marketplace.category.name_invalid");
        await Refused(Post("/categories", new { name = "Outra", icon = "leaf" }), HttpStatusCode.BadRequest, "marketplace.category.description_invalid");
        await Refused(Post("/categories", new { name = "Outra", description = "x", icon = "foguete" }), HttpStatusCode.BadRequest, "marketplace.category.icon_invalid");
        await Refused(Post("/categories", new { name = "PINTURA", description = "x", icon = "leaf" }), HttpStatusCode.Conflict, "marketplace.category.name_taken");
        await Refused(Put("/categories/nada", new { name = "Outra", description = "x", icon = "leaf" }), HttpStatusCode.NotFound, "marketplace.category.not_found");
        await Refused(Put($"/categories/{category}/position", new { position = 0 }), HttpStatusCode.BadRequest, "marketplace.category.position_invalid");
        await Refused(Post($"/categories/{category}/services", new { name = "poda" }), HttpStatusCode.Conflict, "marketplace.service.name_taken");
        await Refused(Post($"/categories/{category}/services", new { name = "Metade", questions = Questions("?") }), HttpStatusCode.BadRequest, "marketplace.questions.invalid");
        await Refused(Put($"/services/{service}", new { name = "Mudou", questions = Questions("?") }), HttpStatusCode.BadRequest, "marketplace.questions.invalid");
        await Refused(Put("/services/nada/active", new { active = true }), HttpStatusCode.NotFound, "marketplace.service.not_found");
        await Refused(Post("/cities", new { ibgeCode = 1 }), HttpStatusCode.BadRequest, "marketplace.city.municipality_invalid");
        await Refused(Post("/cities", new { ibgeCode = 4202404 }), HttpStatusCode.Conflict, "marketplace.city.already_added");
        await Refused(Put("/cities/nada/active", new { active = true }), HttpStatusCode.NotFound, "marketplace.city.not_found");

        (await fixture.Database.Scalar<long>("SELECT count(*) FROM marketplace.catalog_services WHERE name IN ('Metade', 'Mudou')")).Should().Be(0);
    }

    [Fact]
    public async Task AnEmptyBody_NeverTurnsAnythingOff()
    {
        var admin = await AnAdmin();
        var (category, service) = await ACategoryOn(admin);

        foreach (var path in new[] { $"/categories/{category}/active", $"/services/{service}/active", "/cities/blumenau/active" })
        {
            (await admin.Client.Put(Root + path, new { }, admin.AccessToken)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        var seen = await PublicCatalog();
        Find(seen.GetProperty("categories"), category).Should().NotBeNull();
        Find(seen.GetProperty("cities"), "blumenau").Should().NotBeNull();
    }

    [Fact]
    public async Task AProfessional_KeepsTheChoice_WhileTheServiceIsOff_AndGetsItBackWhenItReturns()
    {
        var admin = await AnAdmin();
        var (category, service) = await ACategoryOn(admin);
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        object Choice(params string[] services) => new { services, cities = new[] { "blumenau" }, about = "" };
        string[] Services(JsonElement profile) => [.. profile.GetProperty("services").EnumerateArray().Select(item => item.GetString()!)];
        await Ok(person.Client.SaveProfessionalProfile(person.AccessToken, Choice(service, "cleaning-home")));

        var counted = await Ok(admin.Client.Get(Root, admin.AccessToken));
        Find(counted.GetProperty("categories"), category)!.Value.GetProperty("professionals").GetInt32().Should().Be(1);

        // O último serviço ligado leva a categoria junto.
        var off = await Ok(admin.Client.Put($"{Root}/services/{service}/active", new { active = false }, admin.AccessToken));
        Find(off.GetProperty("categories"), category)!.Value.GetProperty("active").GetBoolean().Should().BeFalse();
        Services(await Ok(person.Client.GetProfessionalProfile(person.AccessToken))).Should().Equal("cleaning-home");
        Services(await Ok(person.Client.SaveProfessionalProfile(person.AccessToken, Choice("painting-doors-and-windows")))).Should().Equal("painting-doors-and-windows");

        await Ok(admin.Client.Put($"{Root}/services/{service}/active", new { active = true }, admin.AccessToken));
        await Ok(admin.Client.Put($"{Root}/categories/{category}/active", new { active = true }, admin.AccessToken));
        Services(await Ok(person.Client.GetProfessionalProfile(person.AccessToken))).Should().Equal("painting-doors-and-windows", service);
    }

    [Fact]
    public async Task ACity_IsFoundInTheOfficialList_AddedOff_AndTurnedOn()
    {
        var admin = await AnAdmin();
        var found = await Ok(admin.Client.Get($"{Root}/municipalities?search=timb%C3%B3%20sc", admin.AccessToken));
        var city = found.EnumerateArray().First();
        city.GetProperty("name").GetString().Should().Be("Timbó");

        await Ok(admin.Client.Post($"{Root}/cities", new { ibgeCode = city.GetProperty("ibgeCode").GetInt32() }, admin.AccessToken));
        Find((await PublicCatalog()).GetProperty("cities"), "timbo-sc").Should().BeNull();
        (await Ok(admin.Client.Get($"{Root}/municipalities?search=timb%C3%B3%20sc", admin.AccessToken))).EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()).Should().NotContain("Timbó");

        await Ok(admin.Client.Put($"{Root}/cities/timbo-sc/active", new { active = true }, admin.AccessToken));
        Find((await PublicCatalog()).GetProperty("cities"), "timbo-sc").Should().NotBeNull();
        (await Ok(admin.Client.Get($"{Root}/municipalities", admin.AccessToken))).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task TheCommonQuestions_AreReplacedAsAWhole()
    {
        var admin = await AnAdmin();
        var before = await Ok(admin.Client.Get(Root, admin.AccessToken));
        var original = before.GetProperty("commonQuestions").EnumerateArray().Single();
        var kept = new
        {
            id = original.GetProperty("id").GetGuid(),
            text = original.GetProperty("text").GetString(),
            kind = "one",
            required = true,
            options = original.GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToArray(),
        };

        var added = await Ok(admin.Client.Put($"{Root}/questions", new { questions = new object[] { kept, new { text = "Tem animal em casa?", kind = "text", required = false } } }, admin.AccessToken));
        added.GetProperty("commonQuestions").EnumerateArray().Select(item => item.GetProperty("text").GetString()).Should().Equal("Como é o imóvel?", "Tem animal em casa?");
        added.GetProperty("commonQuestions")[0].GetProperty("id").GetGuid().Should().Be(kept.id);

        var back = await Ok(admin.Client.Put($"{Root}/questions", new { questions = new object[] { kept } }, admin.AccessToken));
        back.GetProperty("commonQuestions").GetArrayLength().Should().Be(1);
        Find(back.GetProperty("categories"), "painting")!.Value.GetProperty("services")[0].GetProperty("questions").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public async Task MovingACategory_ChangesTheOrderOfTheHome()
    {
        var admin = await AnAdmin();
        var (category, _) = await ACategoryOn(admin);

        await Ok(admin.Client.Put($"{Root}/categories/{category}/position", new { position = 1 }, admin.AccessToken));
        (await PublicCatalog()).GetProperty("categories")[0].GetProperty("code").GetString().Should().Be(category);

        var last = (await Ok(admin.Client.Get(Root, admin.AccessToken))).GetProperty("categories").GetArrayLength();
        await Ok(admin.Client.Put($"{Root}/categories/{category}/position", new { position = last }, admin.AccessToken));
        (await PublicCatalog()).GetProperty("categories")[0].GetProperty("code").GetString().Should().Be("air-conditioning");
    }

    [Fact]
    public async Task ManyAdminsAtTheSameTime_NeverCreateTheSameNameTwice_NorRepeatAPosition()
    {
        var admin = await AnAdmin();
        var name = NewName("Disputada");

        var responses = await ConcurrentRequests.InParallel(
            8,
            index => admin.Client.Post(
                $"{Root}/categories",
                new { name = index % 2 == 0 ? name : NewName("Paralela"), description = "Frase.", icon = "leaf" },
                admin.AccessToken));

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).Should().Be(5, "as quatro de nome livre e uma só das quatro iguais");
        responses.Count(response => response.StatusCode == HttpStatusCode.Conflict).Should().Be(3);
        (await fixture.Database.Scalar<long>("SELECT count(*) - count(DISTINCT position) FROM marketplace.service_categories")).Should().Be(0);
    }
}
