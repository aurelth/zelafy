using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// O cadastro de ponta a ponta pela API, sobre um PostgreSQL de verdade: entrar, concluir o cadastro, o token novo
/// com o papel, o que fica gravado e as barreiras (sem login, dado inválido, segundo envio e envios simultâneos).
/// </summary>
public class ProfileFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private IdentityApiFactory Factory => fixture.Factory;

    private static string[] RolesIn(string accessToken)
        => new JsonWebToken(accessToken).Claims.Where(claim => claim.Type == "role").Select(claim => claim.Value).ToArray();

    private sealed record SignedIn(LoginClient Client, (string Formatted, string E164) Phone, JsonElement Login)
    {
        public string AccessToken => Login.GetProperty("accessToken").GetString()!;
    }

    private async Task<SignedIn> SignIn()
    {
        var phone = TestPhones.New();
        var client = LoginClient.For(Factory);
        await client.RequestCode(phone.Formatted);

        var response = await client.Verify(phone.Formatted, Factory.Sender.LastCodeFor(phone.E164));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return new SignedIn(client, phone, await Json(response));
    }

    private async Task<(string? Name, string[] Roles, string? TermsVersion, DateTimeOffset? AcceptedAt)> Stored(string e164)
    {
        await using var connection = await fixture.Database.Open();
        await using var command = new NpgsqlCommand(
            "SELECT name, roles, terms_version, terms_accepted_at FROM identity.users WHERE phone = @phone", connection);
        command.Parameters.AddWithValue("phone", e164);
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();
        return (
            reader.IsDBNull(0) ? null : reader.GetString(0),
            (string[])reader.GetValue(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3));
    }

    [Fact]
    public async Task ANewUser_LogsInWithoutAProfile_AndTheTokenHasNoRole()
    {
        var session = await SignIn();

        session.Login.GetProperty("isNewUser").GetBoolean().Should().BeTrue();
        session.Login.GetProperty("profileComplete").GetBoolean().Should().BeFalse();
        RolesIn(session.AccessToken).Should().BeEmpty();

        var me = await Json(await session.Client.Me(session.AccessToken));
        me.GetProperty("name").ValueKind.Should().Be(JsonValueKind.Null);
        me.GetProperty("roles").GetArrayLength().Should().Be(0);
        me.GetProperty("profileComplete").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CompletingTheProfile_Answers200WithThePersonAndATokenThatCarriesTheRole()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "professional", acceptedTerms = true });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        LoginClient.RefreshSetCookie(response).Should().BeNull("a sessão é a mesma: o refresh token não muda");

        var user = body.GetProperty("user");
        user.GetProperty("id").GetGuid().Should().Be(session.Login.GetProperty("userId").GetGuid());
        user.GetProperty("name").GetString().Should().Be("Maria Souza");
        user.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).Should().Equal("professional");
        user.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
        user.GetProperty("maskedPhone").GetString().Should().NotContain(session.Phone.E164[^8..]);

        var newToken = body.GetProperty("accessToken").GetString()!;
        newToken.Should().NotBe(session.AccessToken);
        new JsonWebToken(newToken).Subject.Should().Be(new JsonWebToken(session.AccessToken).Subject);
        RolesIn(newToken).Should().Equal("professional");
        body.GetProperty("accessTokenExpiresAt").GetDateTimeOffset().Should().BeAfter(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task TheNewToken_ShowsTheProfileOnTheMeEndpoint()
    {
        var session = await SignIn();
        var completed = await Json(await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = true }));

        var me = await Json(await session.Client.Me(completed.GetProperty("accessToken").GetString()));

        me.GetProperty("name").GetString().Should().Be("Maria Souza");
        me.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).Should().Equal("client");
        me.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task TheProfile_IsStoredWithTheNormalizedNameTheRoleAndTheAcceptance()
    {
        var session = await SignIn();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var response = await session.Client.Profile(session.AccessToken, new { name = "  Maria   da   José  ", role = "professional", acceptedTerms = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await Stored(session.Phone.E164);
        stored.Name.Should().Be("Maria da José");
        stored.Roles.Should().ContainSingle().Which.Should().Be("Professional", "os papéis são gravados pelo nome, como as outras enums");
        stored.TermsVersion.Should().Be("rascunho-1", "a versão vem do appsettings.json até haver os textos finais");
        stored.AcceptedAt.Should().BeAfter(before).And.BeBefore(DateTimeOffset.UtcNow.AddSeconds(5));
    }

    [Fact]
    public async Task ARefreshAfterTheSignUp_ReturnsATokenThatStillCarriesTheRole()
    {
        var session = await SignIn();
        await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "professional", acceptedTerms = true });

        var refreshed = await Json(await session.Client.Refresh());

        RolesIn(refreshed.GetProperty("accessToken").GetString()!).Should().Equal("professional");
    }

    // Pede um código novo para o mesmo celular (apagando os desafios antigos para o intervalo de reenvio não atrapalhar) e entra.
    private async Task<JsonElement> LogInAgain(SignedIn session)
    {
        await fixture.Database.Execute($"DELETE FROM identity.login_challenges WHERE phone = '{session.Phone.E164}'");
        var client = LoginClient.For(Factory);
        await client.RequestCode(session.Phone.Formatted);
        return await Json(await client.Verify(session.Phone.Formatted, Factory.Sender.LastCodeFor(session.Phone.E164)));
    }

    [Fact]
    public async Task LoggingInAgainAfterTheSignUp_SaysTheProfileIsComplete()
    {
        var session = await SignIn();
        await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = true });

        var login = await LogInAgain(session);

        login.GetProperty("isNewUser").GetBoolean().Should().BeFalse();
        login.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
        RolesIn(login.GetProperty("accessToken").GetString()!).Should().Equal("client");
    }

    [Fact]
    public async Task LoggingInAgainWithoutFinishingTheSignUp_SendsThePersonBackToIt()
    {
        var session = await SignIn();

        var login = await LogInAgain(session);

        login.GetProperty("isNewUser").GetBoolean().Should().BeFalse();
        login.GetProperty("profileComplete").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CompletingTwice_Answers409_AndKeepsTheFirstAnswer()
    {
        var session = await SignIn();
        await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = true });

        var second = await session.Client.Profile(session.AccessToken, new { name = "Outra Pessoa", role = "professional", acceptedTerms = true });
        var body = await Json(second);

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(body).Should().Be("identity.profile.already_completed");
        var stored = await Stored(session.Phone.E164);
        stored.Name.Should().Be("Maria Souza");
        stored.Roles.Should().Equal("Client");
    }

    [Fact]
    public async Task ManySubmissionsAtTheSameTime_LetExactlyOneThrough()
    {
        var session = await SignIn();
        const int Parallel = 10;
        using var gate = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, Parallel).Select(index => Task.Run(async () =>
        {
            gate.Wait();
            var role = index % 2 == 0 ? "client" : "professional";
            return await session.Client.Profile(session.AccessToken, new { name = $"Pessoa {(char)('A' + index)}", role, acceptedTerms = true });
        })).ToArray();
        gate.Set();
        var responses = await Task.WhenAll(tasks);

        responses.Count(response => response.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.Conflict).Should().Be(Parallel - 1);

        var winner = responses.Single(response => response.StatusCode == HttpStatusCode.OK);
        var shown = (await Json(winner)).GetProperty("user");
        var stored = await Stored(session.Phone.E164);
        stored.Name.Should().Be(shown.GetProperty("name").GetString());
        stored.Roles.Should().HaveCount(1, "o papel não pode ser gravado duas vezes");
        stored.Roles.Single().ToLowerInvariant().Should().Be(shown.GetProperty("roles")[0].GetString());
    }

    [Theory]
    [InlineData("/api/auth/profile")]
    [InlineData("/api/auth/me")]
    public void TheEndpointsThatDealWithThePerson_DeclareThatTheyRequireAuthorization(string route)
    {
        var endpoints = EndpointsOf(route);

        endpoints.Should().NotBeEmpty();
        endpoints.Should().OnlyContain(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() != null);
    }

    [Fact]
    public void TheRoute_ToChangeTheName_ExistsAndRequiresAuthorization()
    {
        var patch = EndpointsOf("/api/auth/me")
            .Where(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains("PATCH"))
            .ToList();

        patch.Should().ContainSingle();
        patch.Single().Metadata.GetMetadata<IAuthorizeData>().Should().NotBeNull();
    }

    [Theory]
    [InlineData("/api/auth/code")]
    [InlineData("/api/auth/code/verify")]
    [InlineData("/api/auth/refresh")]
    [InlineData("/api/auth/logout")]
    public void TheEndpointsOfTheLoginItself_StayOpen(string route)
    {
        var endpoints = EndpointsOf(route);

        endpoints.Should().NotBeEmpty();
        endpoints.Should().OnlyContain(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() == null);
    }

    private List<RouteEndpoint> EndpointsOf(string route)
        => [.. Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText == route)];

    [Fact]
    public async Task WithoutALogin_TheProfileEndpointAnswers401()
    {
        var client = LoginClient.For(Factory);

        var response = await client.Profile(null, new { name = "Maria Souza", role = "client", acceptedTerms = true });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AGarbageToken_Answers401()
    {
        var client = LoginClient.For(Factory);

        var response = await client.Profile("isto.nao.e-um-token", new { name = "Maria Souza", role = "client", acceptedTerms = true });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ATokenOfAUserThatNoLongerExists_Answers401WithTheSessionCode()
    {
        var session = await SignIn();
        await fixture.Database.Execute($"DELETE FROM identity.users WHERE phone = '{session.Phone.E164}'");

        var response = await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = true });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Code(await Json(response)).Should().Be("identity.session.invalid");
    }

    [Fact]
    public async Task AnInvalidName_Answers400_NamesTheFieldAndSavesNothing()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, new { name = "A", role = "client", acceptedTerms = true });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(body).Should().Be("validation.failed");
        body.GetProperty("errors").EnumerateObject().Select(field => field.Name).Should().ContainSingle()
            .Which.Should().BeEquivalentTo("Name");
        (await Stored(session.Phone.E164)).Name.Should().BeNull();
    }

    [Fact]
    public async Task AnInvalidRole_Answers400_AndSavesNothing()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "admin", acceptedTerms = true });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("errors").EnumerateObject().Select(field => field.Name).Should().ContainSingle()
            .Which.Should().BeEquivalentTo("Role");
        var stored = await Stored(session.Phone.E164);
        stored.Name.Should().BeNull();
        stored.Roles.Should().BeEmpty();
    }

    [Fact]
    public async Task AnEmptyObject_ReportsEveryField()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, new { });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        body.GetProperty("errors").EnumerateObject().Select(field => field.Name.ToLowerInvariant()).Should()
            .BeEquivalentTo("name", "role", "acceptedterms");
    }

    [Fact]
    public async Task WithoutTheAcceptedTerms_Answers400_NamesTheFieldAndSavesNothing()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "client" });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(body).Should().Be("validation.failed");
        body.GetProperty("errors").EnumerateObject().Select(field => field.Name).Should().ContainSingle()
            .Which.Should().BeEquivalentTo("AcceptedTerms");
        var stored = await Stored(session.Phone.E164);
        stored.Name.Should().BeNull();
        stored.Roles.Should().BeEmpty();
        stored.TermsVersion.Should().BeNull();
        stored.AcceptedAt.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task ARefusedOrEmptyAcceptance_Answers400_AndTheProfileCanStillBeCompletedLater(bool? accepted)
    {
        var session = await SignIn();

        var refused = await session.Client.Profile(
            session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = accepted });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Stored(session.Phone.E164)).TermsVersion.Should().BeNull();

        var completed = await session.Client.Profile(
            session.AccessToken, new { name = "Maria Souza", role = "client", acceptedTerms = true });

        completed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Stored(session.Phone.E164)).TermsVersion.Should().NotBeNull();
    }

    [Fact]
    public async Task ARequestWithoutABody_Answers400()
    {
        var session = await SignIn();

        var response = await session.Client.Profile(session.AccessToken, body: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<SignedIn> SignedUp(string role = "client", string name = "Maria Souza")
    {
        var session = await SignIn();
        (await session.Client.Profile(session.AccessToken, new { name, role, acceptedTerms = true })).StatusCode.Should().Be(HttpStatusCode.OK);
        return session;
    }

    [Fact]
    public async Task ChangingTheName_Answers200WithThePersonAndStoresTheNormalizedName()
    {
        var session = await SignedUp("professional");

        var response = await session.Client.UpdateProfile(session.AccessToken, new { name = "  Maria   de Souza  Lima " });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        LoginClient.RefreshSetCookie(response).Should().BeNull("a sessão é a mesma: o refresh token não muda");
        body.GetProperty("id").GetGuid().Should().Be(session.Login.GetProperty("userId").GetGuid());
        body.GetProperty("name").GetString().Should().Be("Maria de Souza Lima");
        body.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).Should().Equal("professional");
        body.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
        body.GetProperty("maskedPhone").GetString().Should().NotContain(session.Phone.E164[^8..]);
        (await Stored(session.Phone.E164)).Name.Should().Be("Maria de Souza Lima");
    }

    [Fact]
    public async Task ChangingTheName_KeepsTheRolesTheAcceptanceAndTheSameToken()
    {
        var session = await SignedUp("professional");
        var before = await Stored(session.Phone.E164);

        await session.Client.UpdateProfile(session.AccessToken, new { name = "Maria de Souza Lima" });

        var after = await Stored(session.Phone.E164);
        after.Roles.Should().Equal(before.Roles);
        after.TermsVersion.Should().Be(before.TermsVersion);
        after.AcceptedAt.Should().Be(before.AcceptedAt);
        var me = await Json(await session.Client.Me(session.AccessToken));
        me.GetProperty("name").GetString().Should().Be("Maria de Souza Lima");
    }

    [Fact]
    public async Task TheNewName_AppearsOnTheMeEndpointAndOnTheNextLogin()
    {
        var session = await SignedUp();
        await session.Client.UpdateProfile(session.AccessToken, new { name = "Maria de Souza Lima" });

        var login = await LogInAgain(session);
        var me = await Json(await session.Client.Me(login.GetProperty("accessToken").GetString()));

        me.GetProperty("name").GetString().Should().Be("Maria de Souza Lima");
    }

    [Fact]
    public async Task ChangingTheName_BeforeTheSignUpIsDone_Answers409AndSavesNothing()
    {
        var session = await SignIn();

        var response = await session.Client.UpdateProfile(session.AccessToken, new { name = "Maria Souza" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(response)).Should().Be("identity.profile.incomplete");
        (await Stored(session.Phone.E164)).Name.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ana1")]
    [InlineData("<script>")]
    public async Task ChangingTheNameToAnInvalidOne_Answers400NamesTheFieldAndKeepsTheOldName(string name)
    {
        var session = await SignedUp();

        var response = await session.Client.UpdateProfile(session.AccessToken, new { name });
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(body).Should().Be("validation.failed");
        body.GetProperty("errors").EnumerateObject().Select(field => field.Name).Should().ContainSingle()
            .Which.Should().BeEquivalentTo("Name");
        (await Stored(session.Phone.E164)).Name.Should().Be("Maria Souza");
    }

    [Fact]
    public async Task ChangingTheNameWithAnEmptyObjectOrNoBody_Answers400()
    {
        var session = await SignedUp();

        var empty = await session.Client.UpdateProfile(session.AccessToken, new { });
        var none = await session.Client.UpdateProfile(session.AccessToken, body: null);

        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        none.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Stored(session.Phone.E164)).Name.Should().Be("Maria Souza");
    }

    [Fact]
    public async Task ChangingTheName_WithoutALoginOrWithAGarbageToken_Answers401()
    {
        var client = LoginClient.For(Factory);

        var without = await client.UpdateProfile(null, new { name = "Maria Souza" });
        var garbage = await client.UpdateProfile("isto.nao.e-um-token", new { name = "Maria Souza" });

        without.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        garbage.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangingTheName_WithATokenOfAUserThatNoLongerExists_Answers401WithTheSessionCode()
    {
        var session = await SignedUp();
        await fixture.Database.Execute($"DELETE FROM identity.users WHERE phone = '{session.Phone.E164}'");

        var response = await session.Client.UpdateProfile(session.AccessToken, new { name = "Maria de Souza Lima" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Code(await Json(response)).Should().Be("identity.session.invalid");
    }

    [Fact]
    public async Task ManyChangesAtTheSameTime_LeaveTheNameOfOneOfThem()
    {
        var session = await SignedUp();
        const int Parallel = 10;
        using var gate = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, Parallel).Select(index => Task.Run(async () =>
        {
            gate.Wait();
            return await session.Client.UpdateProfile(session.AccessToken, new { name = $"Pessoa {(char)('A' + index)}" });
        })).ToArray();
        gate.Set();
        var responses = await Task.WhenAll(tasks);

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
        var names = await Task.WhenAll(responses.Select(async response => (await Json(response)).GetProperty("name").GetString()));
        names.Should().OnlyHaveUniqueItems();
        (await Stored(session.Phone.E164)).Name.Should().BeOneOf(names);
    }

    [Fact]
    public async Task TheRoleOfTheNewToken_OpensTheDoorsOfThatRoleAndOnlyThose()
    {
        var session = await SignIn();
        async Task<HttpStatusCode> Status(string path, string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
            return (await Factory.CreateClient().SendAsync(request)).StatusCode;
        }

        (await Status("/test/professional-only", session.AccessToken)).Should().Be(HttpStatusCode.Forbidden, "antes do cadastro não há papel");

        var completed = await Json(await session.Client.Profile(session.AccessToken, new { name = "Maria Souza", role = "professional", acceptedTerms = true }));
        var token = completed.GetProperty("accessToken").GetString()!;

        (await Status("/test/professional-only", token)).Should().Be(HttpStatusCode.OK);
        (await Status("/test/client-only", token)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task NothingOfTheProfile_EndsUpInTheApiLogs()
    {
        var session = await SignIn();

        var completed = await Json(await session.Client.Profile(session.AccessToken, new { name = "Zuleica Nomeunico", role = "client", acceptedTerms = true }));
        var newToken = completed.GetProperty("accessToken").GetString()!;

        var logs = string.Join('\n', Factory.Logs.Events.Select(LogEventExtensions.Json));
        logs.Should().NotContain("Zuleica").And.NotContain("Nomeunico");
        logs.Should().NotContain(newToken).And.NotContain(session.AccessToken);
    }

    [Fact]
    public async Task NothingOfTheNewName_EndsUpInTheApiLogs()
    {
        var session = await SignedUp();

        await session.Client.UpdateProfile(session.AccessToken, new { name = "Gertrudes Sobrenomeraro" });
        await session.Client.UpdateProfile(session.AccessToken, new { name = "X" });

        var logs = string.Join('\n', Factory.Logs.Events.Select(LogEventExtensions.Json));
        logs.Should().NotContain("Gertrudes").And.NotContain("Sobrenomeraro");
        logs.Should().NotContain(session.AccessToken);
    }
}
