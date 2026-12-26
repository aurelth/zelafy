using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Zelafy.IntegrationTests.Admin;
using Zelafy.Marketplace.Application.Notices;
using static Zelafy.IntegrationTests.Identity.ApiJson;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>A API como no servidor de desenvolvimento: entrar sem código ligado e o Brevo (de mentira) entregando os SMS.</summary>
public sealed class DirectLoginFixture : BrevoApiFixture
{
    internal static readonly IReadOnlyDictionary<string, string?> Enabled = new Dictionary<string, string?>
    {
        ["Identity:DirectLogin:Enabled"] = "true",
    };

    protected override IReadOnlyDictionary<string, string?>? Settings => Enabled;
}

public class DirectLoginTests(DirectLoginFixture fixture) : IClassFixture<DirectLoginFixture>
{
    private LoginClient NewClient()
        => new(fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false }));

    private int SmsTo((string Formatted, string E164) phone)
        => fixture.Brevo.Requests.Count(request => request.Recipient == phone.E164[1..]);

    private async Task<long> Count(string from, string e164)
        => await fixture.Database.Scalar<long>($"SELECT count(*) FROM {from} WHERE phone = @phone", new NpgsqlParameter("phone", e164));

    private async Task<(LoginClient Client, (string Formatted, string E164) Phone, string Token, Guid UserId)> Registered(string role)
    {
        var phone = TestPhones.New();
        var client = NewClient();
        var entered = await Json(await client.EnterDirectly(phone.Formatted));
        var completed = await client.Profile(
            entered.GetProperty("accessToken").GetString(),
            new { name = "Carlos Dias", role, acceptedTerms = true });
        completed.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = (await Json(completed)).GetProperty("accessToken").GetString()!;
        return (client, phone, token, Guid.Parse(new JsonWebToken(token).Subject));
    }

    [Fact]
    public async Task TheMode_SaysThatNoCodeIsRequired_AndIsNeverCached()
    {
        var response = await NewClient().Get("/api/auth/mode");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await Json(response)).GetProperty("codeRequired").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ANewPhone_EntersAndStillHasToCompleteTheProfile_WithoutAnySms()
    {
        var phone = TestPhones.New();
        var client = NewClient();

        var response = await client.EnterDirectly(phone.Formatted);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.GetProperty("isNewUser").GetBoolean().Should().BeTrue();
        body.GetProperty("profileComplete").GetBoolean().Should().BeFalse();
        (await client.Me(body.GetProperty("accessToken").GetString())).StatusCode.Should().Be(HttpStatusCode.OK);

        var cookie = LoginClient.RefreshSetCookie(response)!;
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().BeTrue();
        (await client.Refresh()).StatusCode.Should().Be(HttpStatusCode.OK, "a sessão é igual à de quem entra com código");

        SmsTo(phone).Should().Be(0);
        (await Count("identity.login_challenges", phone.E164)).Should().Be(0);
    }

    [Fact]
    public async Task AKnownPhone_EntersInTheSameAccount()
    {
        var (_, phone, _, userId) = await Registered("client");

        var body = await Json(await NewClient().EnterDirectly(phone.Formatted));

        body.GetProperty("userId").GetGuid().Should().Be(userId);
        body.GetProperty("isNewUser").GetBoolean().Should().BeFalse();
        body.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task AnAdmin_DoesNotEnterWithoutTheCode_AndEntersWithTheOneSentBySms()
    {
        var (owner, phone, _, userId) = await Registered("client");
        await AdminTestKit.GrantAdmin(fixture.Database, owner, userId);
        var client = NewClient();

        var refused = await client.EnterDirectly(phone.Formatted);

        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        Code(await Json(refused)).Should().Be("identity.login.code_required");
        LoginClient.RefreshSetCookie(refused).Should().BeNull();
        client.RefreshCookie.Should().BeNull();

        (await client.RequestCode(phone.Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        SmsTo(phone).Should().Be(1);
        var verified = await client.Verify(phone.Formatted, fixture.Brevo.LastCodeSentTo(phone.E164));
        verified.StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.Get("/api/admin/access", (await Json(verified)).GetProperty("accessToken").GetString()))
            .IsSuccessStatusCode.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("(47) 3312-3456")]
    public async Task AnInvalidPhone_IsRefused(string phone)
    {
        var response = await NewClient().EnterDirectly(phone);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        LoginClient.RefreshSetCookie(response).Should().BeNull();
    }

    [Fact]
    public async Task TheSameNewPhoneEnteringManyTimesAtOnce_CreatesOneAccount()
    {
        var phone = TestPhones.New();

        var responses = await ConcurrentRequests.InParallel(12, _ => NewClient().EnterDirectly(phone.Formatted));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.OK);
        (await Count("identity.users", phone.E164)).Should().Be(1);
    }

    [Fact]
    public async Task TheDecisionOfTheAdmin_StaysInTheLog_AndNoSmsGoesOut()
    {
        var person = await Registered("professional");
        await AdminTestKit.SendForReview(person.Client, person.Token);
        var admin = await Registered("client");
        var adminToken = await AdminTestKit.GrantAdmin(fixture.Database, admin.Client, admin.UserId);

        (await admin.Client.Post($"/api/admin/verifications/{person.UserId}/approval", body: null, adminToken))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<IVerificationNoticeDispatcher>().DispatchDue(default)).Should().BeGreaterThanOrEqualTo(1);
        }

        SmsTo(person.Phone).Should().Be(0);
        fixture.Factory.Logs.Events.Select(logEvent => logEvent.RenderMessage()).Should()
            .Contain(message => message.Contains("Aviso por SMS para", StringComparison.Ordinal) && message.Contains("foi aprovado", StringComparison.Ordinal));
    }
}

/// <summary>Onde a opção está desligada (o padrão: Staging e Production), nada muda.</summary>
public class DirectLoginOffTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    [Fact]
    public async Task TheMode_SaysThatTheCodeIsRequired()
    {
        var response = await LoginClient.For(fixture.Factory).Get("/api/auth/mode");

        (await Json(response)).GetProperty("codeRequired").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task TheRoute_DoesNotExist_AndCreatesNothing()
    {
        var phone = TestPhones.New();

        var response = await LoginClient.For(fixture.Factory).EnterDirectly(phone.Formatted);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Code(await Json(response)).Should().StartWith("http.", "quem responde é o roteamento: a rota não foi publicada");
        LoginClient.RefreshSetCookie(response).Should().BeNull();
        (await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM identity.users WHERE phone = @phone", new NpgsqlParameter("phone", phone.E164))).Should().Be(0);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void TurnedOnByMistake_TheApiRefusesToStart(string environment)
    {
        using var wrong = new DirectLoginInApiFactory(environment);

        var start = () => wrong.CreateClient();

        start.Should().Throw<Exception>().Which.ToString().Should().Contain("Identity:DirectLogin:Enabled");
    }

    private sealed class DirectLoginInApiFactory(string environment) : ApiFactory
    {
        protected override string EnvironmentName => environment;

        protected override string DocumentStorage => string.Empty;

        protected override IReadOnlyDictionary<string, string?> ExtraSettings => DirectLoginFixture.Enabled;
    }
}
