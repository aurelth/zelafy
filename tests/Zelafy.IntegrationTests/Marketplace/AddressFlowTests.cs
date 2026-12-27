using System.Net;
using System.Text.Json;
using Zelafy.IntegrationTests.Admin;
using Zelafy.IntegrationTests.Identity;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>"Onde vai ser?", de ponta a ponta pela API e sobre um PostgreSQL de verdade: o CEP e a lista de espera.</summary>
public class AddressFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private const string PostalCodePath = "/api/marketplace/postal-code";
    private const string ChapecoPath = "/api/marketplace/waiting-list/4204202";

    private Task<HttpResponseMessage> Find(string? postalCode) => LoginClient.For(fixture.Factory).Post(PostalCodePath, new { postalCode });

    private Task<long> EntriesOf(Guid userId)
        => fixture.Database.Scalar<long>($"SELECT count(*) FROM marketplace.waiting_list WHERE user_id = '{userId}' AND ibge_code = 4204202");

    [Fact]
    public async Task Anyone_FindsTheAddressOfAPostalCode_WithoutALogin()
    {
        var response = await Find("89010-100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var address = await Json(response);
        address.GetProperty("street").GetString().Should().Be("Rua de Teste");
        address.GetProperty("neighborhood").GetString().Should().Be("Centro");
        address.GetProperty("city").GetString().Should().Be("Blumenau");
        address.GetProperty("ibgeCode").GetInt32().Should().Be(4202404);
        address.GetProperty("served").GetBoolean().Should().BeTrue();

        var outside = await Json(await Find("89801000"));
        outside.GetProperty("street").ValueKind.Should().Be(JsonValueKind.Null);
        outside.GetProperty("served").GetBoolean().Should().BeFalse();
    }

    [Theory]
    [InlineData("123", HttpStatusCode.BadRequest, "marketplace.postal_code.invalid")]
    [InlineData(null, HttpStatusCode.BadRequest, "marketplace.postal_code.invalid")]
    [InlineData("99999999", HttpStatusCode.NotFound, "marketplace.postal_code.not_found")]
    public async Task APostalCodeThatIsWrong_SaysWhy(string? postalCode, HttpStatusCode status, string code)
    {
        var response = await Find(postalCode);

        response.StatusCode.Should().Be(status);
        Code(await Json(response)).Should().Be(code);
    }

    [Fact]
    public async Task ThePostalCode_NeverReachesTheLogs()
    {
        await Find("89010-100");
        await Find("98765432");

        var logs = string.Join('\n', fixture.Factory.Logs.Events.Select(entry => entry.RenderMessage() + string.Join(' ', entry.Properties.Values)));
        logs.Should().NotBeEmpty();
        logs.Should().NotContain("89010100").And.NotContain("89010-100").And.NotContain("98765432");
    }

    [Fact]
    public async Task APerson_JoinsTheWaitingListOnce_EvenTouchingTwice()
    {
        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        (await Json(await person.Client.Get(ChapecoPath, person.AccessToken))).GetProperty("joined").GetBoolean().Should().BeFalse();

        var answers = await Task.WhenAll(
            person.Client.Put(ChapecoPath, new { }, person.AccessToken),
            person.Client.Put(ChapecoPath, new { }, person.AccessToken));

        answers.Should().OnlyContain(answer => answer.StatusCode == HttpStatusCode.OK);
        (await EntriesOf(person.UserId)).Should().Be(1);
        var now = await Json(await person.Client.Get(ChapecoPath, person.AccessToken));
        now.GetProperty("joined").GetBoolean().Should().BeTrue();
        now.GetProperty("city").GetString().Should().Be("Chapecó");
        now.GetProperty("state").GetString().Should().Be("SC");
    }

    [Fact]
    public async Task TheWaitingList_NeedsALogin_ACityThatExists_AndOneNotServedYet()
    {
        (await LoginClient.For(fixture.Factory).Put(ChapecoPath, new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await LoginClient.For(fixture.Factory).Get(ChapecoPath)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var person = await MarketplaceSignIn.SignIn(fixture.Factory);
        var served = await person.Client.Put("/api/marketplace/waiting-list/4202404", new { }, person.AccessToken);
        served.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(served)).Should().Be("marketplace.waiting_list.city_open");
        (await person.Client.Put("/api/marketplace/waiting-list/1", new { }, person.AccessToken)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}

/// <summary>A API com a procura de CEP limitada a 2 por endereço, e os serviços de CEP fora do ar.</summary>
public sealed class PostalCodeLimitFixture : IdentityApiFixture
{
    protected override IReadOnlyDictionary<string, string?>? Settings { get; } = new Dictionary<string, string?>
    {
        ["RateLimiting:PostalCode:PermitLimit"] = "2",
        ["RateLimiting:PostalCode:Window"] = "01:00:00",
    };
}

public class PostalCodeLimitTests(PostalCodeLimitFixture fixture) : IClassFixture<PostalCodeLimitFixture>
{
    [Fact]
    public async Task WithTheServicesDown_TheAnswerIs503_AndTheExcessIs429()
    {
        fixture.Factory.PostalServices.Down = true;
        var client = LoginClient.For(fixture.Factory);

        for (var i = 0; i < 2; i++)
        {
            var response = await client.Post("/api/marketplace/postal-code", new { postalCode = "89010100" });
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            Code(await Json(response)).Should().Be("marketplace.postal_code.unavailable");
        }

        (await client.Post("/api/marketplace/postal-code", new { postalCode = "89010100" })).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await client.Get("/api/marketplace/catalog")).StatusCode.Should().Be(HttpStatusCode.OK, "o limite é só do CEP");
    }
}
