using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Zelafy.IntegrationTests.Identity;
using Zelafy.Marketplace.Domain;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>
/// O passo 1 do "Atender pelo Zelafy" de ponta a ponta pela API, sobre um PostgreSQL de verdade: salvar o perfil, o
/// papel de profissional que vem junto (no banco, em quem consulta e no token que vem depois), trocar o perfil, as
/// barreiras (sem login, cadastro por concluir, dado inválido) e envios simultâneos.
/// </summary>
public class ProfessionalProfileFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private IdentityApiFactory Factory => fixture.Factory;

    private sealed record SignedIn(LoginClient Client, (string Formatted, string E164) Phone, string AccessToken, Guid UserId);

    // Entra com um celular novo; quem pede conclui o cadastro (como cliente, por padrão) ou fica sem concluí-lo.
    private async Task<SignedIn> SignIn(string? startingRole = "client")
    {
        var phone = TestPhones.New();
        var client = LoginClient.For(Factory);
        var token = await client.LogIn(Factory, phone);
        var userId = Guid.Parse(new JsonWebToken(token).Subject);

        if (startingRole is not null)
        {
            var completed = await client.Profile(token, new { name = "Maria Souza", role = startingRole });
            completed.StatusCode.Should().Be(HttpStatusCode.OK);
            token = (await Json(completed)).GetProperty("accessToken").GetString()!;
        }

        return new SignedIn(client, phone, token, userId);
    }

    private static string[] RolesIn(string accessToken)
        => new JsonWebToken(accessToken).Claims.Where(claim => claim.Type == "role").Select(claim => claim.Value).ToArray();

    private static string[] Strings(JsonElement array) => [.. array.EnumerateArray().Select(item => item.GetString()!)];

    private async Task<(string[] Services, string[] Cities, string About, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)?> Stored(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand(
            "SELECT services, cities, about, created_at, updated_at FROM marketplace.professional_profiles WHERE user_id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return ((string[])reader.GetValue(0), (string[])reader.GetValue(1), reader.GetString(2), reader.GetFieldValue<DateTimeOffset>(3), reader.GetFieldValue<DateTimeOffset>(4));
    }

    private async Task<long> StoredCount(Guid userId)
        => await fixture.Database.Scalar<long>("SELECT count(*) FROM marketplace.professional_profiles WHERE user_id = @id", new NpgsqlParameter("id", userId));

    private async Task<string[]> StoredRoles(Guid userId)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand("SELECT roles FROM identity.users WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", userId);
        return (string[])(await command.ExecuteScalarAsync())!;
    }

    private static object Body(string[]? services = null, string[]? cities = null, string? about = "8 anos de experiência.")
        => new { services = services ?? ["air-conditioning", "electrical"], cities = cities ?? ["blumenau"], about };

    [Fact]
    public async Task AClient_SavesTheProfile_AndTheAnswerShowsItAsItWasSaved()
    {
        var person = await SignIn();

        var response = await person.Client.SaveProfessionalProfile(person.AccessToken, Body());
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        Strings(body.GetProperty("services")).Should().Equal("air-conditioning", "electrical");
        Strings(body.GetProperty("cities")).Should().Equal("blumenau");
        body.GetProperty("about").GetString().Should().Be("8 anos de experiência.");
        body.GetProperty("updatedAt").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task TheProfile_IsStoredWithTheListsInTheOrderOfTheCatalogAndTheNormalizedText()
    {
        var person = await SignIn();

        await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            Body(services: ["painting", "cleaning", "painting"], cities: ["itajai", "blumenau"], about: "  Pinto e limpo.\r\nPontual.  "));

        var stored = (await Stored(person.UserId))!.Value;
        stored.Services.Should().Equal("cleaning", "painting");
        stored.Cities.Should().Equal("blumenau", "itajai");
        stored.About.Should().Be("Pinto e limpo.\nPontual.");
        stored.CreatedAt.Should().Be(stored.UpdatedAt);
    }

    [Fact]
    public async Task SavingTheProfile_MakesTheClientAProfessionalToo_ForTheMeEndpointAndTheNextToken()
    {
        var person = await SignIn("client");
        RolesIn(person.AccessToken).Should().Equal("client");

        var saved = await person.Client.SaveProfessionalProfile(person.AccessToken, Body());
        saved.StatusCode.Should().Be(HttpStatusCode.OK);

        var me = await Json(await person.Client.Me(person.AccessToken));
        Strings(me.GetProperty("roles")).Should().Equal("client", "professional");
        (await StoredRoles(person.UserId)).Should().Equal("Client", "Professional");

        var refreshed = await Json(await person.Client.Refresh());
        RolesIn(refreshed.GetProperty("accessToken").GetString()!).Should().BeEquivalentTo("client", "professional");
    }

    [Fact]
    public async Task APersonWhoSignedUpAsAProfessional_SavesWithoutGettingTheRoleTwice()
    {
        var person = await SignIn("professional");

        var response = await person.Client.SaveProfessionalProfile(person.AccessToken, Body());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await StoredRoles(person.UserId)).Should().Equal("Professional");
    }

    [Fact]
    public async Task BeforeSaving_TheProfileDoesNotExist_AndAfterwardsItDoes()
    {
        var person = await SignIn();

        var before = await person.Client.GetProfessionalProfile(person.AccessToken);
        before.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(before)).Should().Be("marketplace.professional_profile.not_found");

        await person.Client.SaveProfessionalProfile(person.AccessToken, Body(services: ["plumbing"], cities: ["joinville", "itapema"], about: "Encanador."));

        var after = await person.Client.GetProfessionalProfile(person.AccessToken);
        var body = await Json(after);
        after.StatusCode.Should().Be(HttpStatusCode.OK);
        after.Headers.CacheControl!.NoStore.Should().BeTrue();
        Strings(body.GetProperty("services")).Should().Equal("plumbing");
        Strings(body.GetProperty("cities")).Should().Equal("itapema", "joinville");
        body.GetProperty("about").GetString().Should().Be("Encanador.");
    }

    [Fact]
    public async Task EachPerson_OnlySeesTheirOwnProfile()
    {
        var first = await SignIn();
        var second = await SignIn();
        await first.Client.SaveProfessionalProfile(first.AccessToken, Body(services: ["painting"], about: "Do primeiro."));

        var seenBySecond = await second.Client.GetProfessionalProfile(second.AccessToken);

        seenBySecond.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await StoredCount(second.UserId)).Should().Be(0);
    }

    [Fact]
    public async Task SavingAgain_ReplacesTheProfile_KeepsTheCreationInstantAndDoesNotRepeatTheRole()
    {
        var person = await SignIn();
        await person.Client.SaveProfessionalProfile(person.AccessToken, Body());
        var first = (await Stored(person.UserId))!.Value;

        var again = await person.Client.SaveProfessionalProfile(
            person.AccessToken,
            Body(services: ["painting"], cities: ["florianopolis", "joinville"], about: ""));
        var body = await Json(again);

        again.StatusCode.Should().Be(HttpStatusCode.OK);
        Strings(body.GetProperty("services")).Should().Equal("painting");
        body.GetProperty("about").GetString().Should().BeEmpty();
        var stored = (await Stored(person.UserId))!.Value;
        stored.Services.Should().Equal("painting");
        stored.Cities.Should().Equal("florianopolis", "joinville");
        stored.About.Should().BeEmpty();
        stored.CreatedAt.Should().Be(first.CreatedAt);
        stored.UpdatedAt.Should().BeAfter(first.UpdatedAt);
        (await StoredCount(person.UserId)).Should().Be(1);
        (await StoredRoles(person.UserId)).Should().Equal("Client", "Professional");
    }

    [Fact]
    public async Task TheAboutText_IsOptional_WhetherOmittedOrNull()
    {
        var person = await SignIn();

        var omitted = await person.Client.SaveProfessionalProfile(person.AccessToken, new { services = new[] { "cleaning" }, cities = new[] { "blumenau" } });
        var nulled = await person.Client.SaveProfessionalProfile(person.AccessToken, new { services = new[] { "cleaning" }, cities = new[] { "blumenau" }, about = (string?)null });

        omitted.StatusCode.Should().Be(HttpStatusCode.OK);
        nulled.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(nulled)).GetProperty("about").GetString().Should().BeEmpty();
        (await Stored(person.UserId))!.Value.About.Should().BeEmpty();
    }

    [Fact]
    public async Task TheLimitOfTheAboutText_IsThreeHundredCharacters()
    {
        var person = await SignIn();

        var exact = await person.Client.SaveProfessionalProfile(person.AccessToken, Body(about: new string('a', 300)));
        var over = await person.Client.SaveProfessionalProfile(person.AccessToken, Body(about: new string('b', 301)));

        exact.StatusCode.Should().Be(HttpStatusCode.OK);
        over.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Stored(person.UserId))!.Value.About.Should().Be(new string('a', 300), "o envio recusado não troca o que já estava salvo");
    }

    public static TheoryData<string, string> InvalidBodies => new()
    {
        { "services", """{"services":[],"cities":["blumenau"],"about":""}""" },
        { "services", """{"services":["unknown"],"cities":["blumenau"],"about":""}""" },
        { "services", """{"services":["Cleaning"],"cities":["blumenau"],"about":""}""" },
        { "services", """{"cities":["blumenau"]}""" },
        { "services", """{"services":[null],"cities":["blumenau"]}""" },
        { "cities", """{"services":["cleaning"],"cities":[],"about":""}""" },
        { "cities", """{"services":["cleaning"],"cities":["nowhere"],"about":""}""" },
        { "cities", """{"services":["cleaning"]}""" },
        { "cities", """{"services":["cleaning"],"cities":["cleaning"]}""" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task AnInvalidChoice_Answers400_NamesTheField_AndSavesNothingNorTheRole(string field, string json)
    {
        var person = await SignIn();
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/marketplace/professional-profile") { Content = content };
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {person.AccessToken}");
        using var http = Factory.CreateClient();

        var response = await http.SendAsync(request);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(body).Should().Be("validation.failed");
        body.GetProperty("errors").EnumerateObject().Select(property => property.Name.ToLowerInvariant()).Should().Contain(field);
        (await StoredCount(person.UserId)).Should().Be(0);
        (await StoredRoles(person.UserId)).Should().Equal("Client");
    }

    [Fact]
    public async Task EveryWrongField_IsNamedInTheSameAnswer()
    {
        var person = await SignIn();

        var response = await person.Client.SaveProfessionalProfile(person.AccessToken, Body(services: [], cities: [], about: new string('a', 301)));
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("errors").EnumerateObject().Select(property => property.Name.ToLowerInvariant())
            .Should().BeEquivalentTo("services", "cities", "about");
    }

    [Fact]
    public async Task BeforeFinishingTheSignUp_SavingAnswers409_AndSavesNothing()
    {
        var person = await SignIn(startingRole: null);

        var response = await person.Client.SaveProfessionalProfile(person.AccessToken, Body());
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(body).Should().Be("identity.profile.incomplete");
        (await StoredCount(person.UserId)).Should().Be(0);
        (await StoredRoles(person.UserId)).Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutALogin_BothRoutesAnswer401()
    {
        var client = LoginClient.For(Factory);

        var read = await client.GetProfessionalProfile(null);
        var write = await client.SaveProfessionalProfile(null, Body());

        read.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        write.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ATokenOfAPersonWhoDoesNotExistAnymore_IsRefusedLikeABadSession()
    {
        var person = await SignIn();
        await fixture.Database.Execute($"DELETE FROM identity.user_sessions WHERE user_id = '{person.UserId}'; DELETE FROM identity.users WHERE id = '{person.UserId}'");

        var response = await person.Client.SaveProfessionalProfile(person.AccessToken, Body());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Code(await Json(response)).Should().Be("identity.session.invalid");
        (await StoredCount(person.UserId)).Should().Be(0);
    }

    [Fact]
    public async Task ManySavesAtTheSameTime_AllSucceed_AndLeaveOneProfileAndOneRole()
    {
        var person = await SignIn();
        const int Parallel = 10;

        var responses = await ConcurrentRequests.InParallel(
            Parallel,
            index => person.Client.SaveProfessionalProfile(
                person.AccessToken,
                Body(services: [OfferedService(index)], cities: ["blumenau"], about: $"Envio {index}.")));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
        (await StoredCount(person.UserId)).Should().Be(1);
        (await StoredRoles(person.UserId)).Should().Equal("Client", "Professional");
        var stored = (await Stored(person.UserId))!.Value;
        stored.Services.Should().ContainSingle();
        var sent = int.Parse(stored.About["Envio ".Length..^1], System.Globalization.CultureInfo.InvariantCulture);
        stored.Services.Single().Should().Be(OfferedService(sent), "o perfil guardado é inteiro de um envio só, nunca uma mistura de dois");
    }

    private static string OfferedService(int index) => OfferedServices.All[index % OfferedServices.All.Count];

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public void TheRoutes_DeclareThatTheyRequireAuthorization(string method)
    {
        var endpoints = EndpointsOf("/api/marketplace/professional-profile")
            .Where(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method))
            .ToList();

        endpoints.Should().ContainSingle();
        endpoints.Single().Metadata.GetMetadata<IAuthorizeData>().Should().NotBeNull();
    }

    [Fact]
    public void OnlyGetAndPut_Exist()
    {
        var methods = EndpointsOf("/api/marketplace/professional-profile")
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            .ToList();

        methods.Should().BeEquivalentTo("GET", "PUT");
    }

    private List<RouteEndpoint> EndpointsOf(string route)
        => [.. Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText == route)];
}
