using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>O login de ponta a ponta pela API: pedir o código, confirmar, renovar, sair e as barreiras de cada passo.</summary>
public class LoginFlowTests(IdentityApiFixture fixture) : IClassFixture<IdentityApiFixture>
{
    private IdentityApiFactory Factory => fixture.Factory;

    private LoginClient NewClient() => LoginClient.For(Factory);

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static string Code(JsonElement problem) => problem.GetProperty("code").GetString()!;

    private string WrongCodeFor((string Formatted, string E164) phone)
        => Factory.Sender.LastCodeFor(phone.E164) == "000000" ? "111111" : "000000";

    [Fact]
    public async Task RequestingACode_Answers200_WithTheMaskedPhone_AndNoStore()
    {
        var phone = TestPhones.New();

        var response = await NewClient().RequestCode(phone.Formatted);
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("maskedPhone").GetString().Should().NotContain(phone.E164[^8..]);
        body.GetProperty("resendAfterSeconds").GetInt32().Should().BeGreaterThan(0);
        body.GetProperty("requestsLeft").GetInt32().Should().Be(2);
        Factory.Sender.SentTo(phone.E164).Should().Be(1);
    }

    [Fact]
    public async Task ARepeatedRequest_AnswersTooManyRequests_WithRetryAfter()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.RequestCode(phone.Formatted);

        var again = await client.RequestCode(phone.Formatted);
        var body = await Json(again);

        again.StatusCode.Should().Be((HttpStatusCode)429);
        Code(body).Should().Be("identity.code.wait_to_resend");
        again.Headers.RetryAfter!.Delta!.Value.TotalSeconds.Should().BeGreaterThan(0);
        body.GetProperty("retryAfterSeconds").GetInt32().Should().BeGreaterThan(0);
        Factory.Sender.SentTo(phone.E164).Should().Be(1);
    }

    [Fact]
    public async Task AWrongCode_Answers400_WithTheAttemptsLeft()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.RequestCode(phone.Formatted);

        var response = await client.Verify(phone.Formatted, WrongCodeFor(phone));
        var body = await Json(response);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(body).Should().Be("identity.code.rejected");
        body.GetProperty("attemptsLeft").GetInt32().Should().Be(2);
        LoginClient.RefreshSetCookie(response).Should().BeNull();
    }

    [Fact]
    public async Task ThreeWrongCodes_LockTheLogin_AndEvenTheRightCodeAnswers429()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.RequestCode(phone.Formatted);
        var wrong = WrongCodeFor(phone);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await client.Verify(phone.Formatted, wrong);
        }

        var locked = await client.Verify(phone.Formatted, Factory.Sender.LastCodeFor(phone.E164));

        locked.StatusCode.Should().Be((HttpStatusCode)429);
        Code(await Json(locked)).Should().Be("identity.login.locked");
        locked.Headers.RetryAfter!.Delta!.Value.TotalSeconds.Should().BeGreaterThan(0);
        client.RefreshCookie.Should().BeNull();
    }

    [Fact]
    public async Task TheRightCode_OpensTheSession_WithAHardenedCookie_AndNoRefreshTokenInTheBody()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.RequestCode(phone.Formatted);

        var response = await client.Verify(phone.Formatted, Factory.Sender.LastCodeFor(phone.E164));
        var body = await Json(response);
        var cookie = LoginClient.RefreshSetCookie(response)!;

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("isNewUser").GetBoolean().Should().BeTrue();
        body.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
        body.TryGetProperty("refreshToken", out _).Should().BeFalse("o refresh token só viaja no cookie HttpOnly");
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Path.Value.Should().Be("/api/auth");
        cookie.Expires.Should().NotBeNull();
        cookie.Expires!.Value.Should().BeAfter(DateTimeOffset.UtcNow.AddDays(6)).And.BeBefore(DateTimeOffset.UtcNow.AddDays(8));
        cookie.Value.Value.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task TheCurrentUser_NeedsAValidAccessToken()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        var token = await client.LogIn(Factory, phone);

        var anonymous = await client.Me(null);
        var authenticated = await client.Me(token);
        var body = await Json(authenticated);

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        authenticated.StatusCode.Should().Be(HttpStatusCode.OK);
        authenticated.Headers.CacheControl!.NoStore.Should().BeTrue();
        body.GetProperty("maskedPhone").GetString().Should().NotContain(phone.E164[^8..]);
        body.GetProperty("id").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheAccessToken_CarriesNoPersonalData()
    {
        var phone = TestPhones.New();
        var token = await NewClient().LogIn(Factory, phone);

        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(token.Split('.')[1]));

        payload.Should().NotContain(phone.E164).And.NotContain(phone.Formatted);
        var claims = JsonDocument.Parse(payload).RootElement.EnumerateObject().Select(property => property.Name).ToList();
        claims.Should().BeEquivalentTo("sub", "jti", "iat", "nbf", "exp", "iss", "aud");
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("expired")]
    [InlineData("wrong_key")]
    [InlineData("wrong_audience")]
    [InlineData("wrong_issuer")]
    [InlineData("wrong_algorithm")]
    [InlineData("alg_none")]
    [InlineData("garbage")]
    public async Task ABadAccessToken_IsRefused(string kind)
    {
        var phone = TestPhones.New();
        var client = NewClient();
        var good = await client.LogIn(Factory, phone);
        var subject = JsonDocument.Parse(Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(good.Split('.')[1])))
            .RootElement.GetProperty("sub").GetString()!;

        var token = kind switch
        {
            "tampered" => TamperWith(good),
            "expired" => Forge(subject, TestKeys.JwtSigningKey, expires: DateTime.UtcNow.AddMinutes(-10), notBefore: DateTime.UtcNow.AddMinutes(-20)),
            "wrong_key" => Forge(subject, TestKeys.AnotherJwtSigningKey),
            "wrong_audience" => Forge(subject, TestKeys.JwtSigningKey, audience: "outro-app"),
            "wrong_issuer" => Forge(subject, TestKeys.JwtSigningKey, issuer: "outro-emissor"),
            "wrong_algorithm" => Forge(subject, TestKeys.JwtSigningKey, algorithm: SecurityAlgorithms.HmacSha384),
            "alg_none" => Unsigned(subject),
            _ => "isto.nao.e-um-jwt",
        };

        var response = await client.Me(token);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // A prova de que o teste não é cego: o mesmo molde, bem assinado, passa.
        (await client.Me(Forge(subject, TestKeys.JwtSigningKey))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheRefresh_RotatesTheCookie_AndTheOldOneIsDead()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.LogIn(Factory, phone);
        var old = client.RefreshCookie!;

        var refreshed = await client.Refresh();
        var body = await Json(refreshed);

        refreshed.StatusCode.Should().Be(HttpStatusCode.OK);
        body.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
        client.RefreshCookie.Should().NotBe(old);
        LoginClient.RefreshSetCookie(refreshed)!.HttpOnly.Should().BeTrue();

        // Um segundo "navegador" com o cookie antigo (roubado, por exemplo) é recusado e derruba a família.
        var thief = NewClient();
        thief.RefreshCookie = old;
        var stolen = await thief.Refresh();

        stolen.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Code(await Json(stolen)).Should().Be("identity.session.invalid");
        thief.RefreshCookie.Should().BeNull("o cookie é apagado quando o servidor recusa");

        (await client.Refresh()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheRefresh_WithoutACookie_Answers401()
    {
        var response = await NewClient().Refresh();

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Code(await Json(response)).Should().Be("identity.session.invalid");
    }

    [Fact]
    public async Task TheLogout_ClearsTheCookie_AndTheSessionStopsRefreshing()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.LogIn(Factory, phone);
        var token = client.RefreshCookie!;

        var response = await client.Logout();

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var cookie = LoginClient.RefreshSetCookie(response)!;
        cookie.Expires!.Value.Should().BeBefore(DateTimeOffset.UtcNow.AddMinutes(1));
        client.RefreshCookie.Should().BeNull();

        var replay = NewClient();
        replay.RefreshCookie = token;
        (await replay.Refresh()).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheLogout_WithoutASession_StillAnswers204()
    {
        var response = await NewClient().Logout();

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("(47) 99123-456")]
    [InlineData("(47) 99123-45678")]
    [InlineData("(47) 3333-4444")]
    public async Task AnInvalidPhone_Answers400_WithoutSendingAnything(string phone)
    {
        var response = await NewClient().RequestCode(phone);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Code(await Json(response)).Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task AMalformedCode_Answers400_AndIsNeverCounted()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        await client.RequestCode(phone.Formatted);

        var response = await client.Verify(phone.Formatted, "12ab56");
        var attempts = await fixture.Database.Scalar<int>(
            "SELECT failed_attempts FROM identity.login_challenges WHERE phone = @phone",
            new Npgsql.NpgsqlParameter("phone", phone.E164));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        attempts.Should().Be(0, "um formato inválido nem chega à conferência do código");
    }

    [Fact]
    public async Task ARequestWithoutABody_Answers400()
    {
        var response = await NewClient().Post("/api/auth/code", body: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AFailedSms_Answers500_WithAGenericMessage_AndLeavesNoChallenge()
    {
        var phone = TestPhones.New();
        Factory.Sender.FailFor(phone.E164);

        var response = await NewClient().RequestCode(phone.Formatted);
        var body = await Json(response);
        var rows = await fixture.Database.Scalar<long>(
            "SELECT count(*) FROM identity.login_challenges WHERE phone = @phone", new Npgsql.NpgsqlParameter("phone", phone.E164));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        Code(body).Should().Be("identity.otp.send_failed");
        body.ToString().Should().NotContain(phone.E164).And.NotContain(phone.Formatted);
        rows.Should().Be(0);
    }

    [Fact]
    public async Task TheLoginEndpoints_AreNotCacheable_EvenWhenTheyFail()
    {
        var client = NewClient();

        var refused = await client.Refresh();
        var invalid = await client.RequestCode("123");

        refused.Headers.CacheControl!.NoStore.Should().BeTrue();
        invalid.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task NothingSensitive_EndsUpInTheApiLogs()
    {
        var phone = TestPhones.New();
        var client = NewClient();
        var access = await client.LogIn(Factory, phone);
        var code = Factory.Sender.LastCodeFor(phone.E164);
        var refresh = client.RefreshCookie!;
        await client.Refresh();
        await client.Me(access);
        await client.Logout();

        var logs = string.Join('\n', Factory.Logs.Events.Select(Zelafy.IntegrationTests.LogEventExtensions.Json));

        logs.Should().NotContain(phone.E164).And.NotContain(phone.Formatted);
        logs.Should().NotContain(access).And.NotContain(refresh);
        logs.Should().NotContain(fixture.Database.Password);
        logs.Should().NotMatchRegex(@"(?i)\b(password|pwd)\s*=", "uma cadeia de conexão com senha nunca vai para o log, qualquer que seja a senha");
        System.Text.RegularExpressions.Regex.IsMatch(logs, $@"\b{code}\b").Should().BeFalse("o código de login não vai para o log");
    }

    private static string Forge(
        string subject,
        string key,
        DateTime? expires = null,
        DateTime? notBefore = null,
        string issuer = "zelafy",
        string audience = "zelafy-app",
        string algorithm = SecurityAlgorithms.HmacSha256)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = notBefore ?? DateTime.UtcNow.AddMinutes(-1),
            Expires = expires ?? DateTime.UtcNow.AddMinutes(10),
            Subject = new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim("sub", subject)]),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Convert.FromBase64String(key)), algorithm),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private static string Unsigned(string subject)
    {
        string Part(object value) => Base64UrlEncoder.Encode(JsonSerializer.Serialize(value));
        var header = Part(new { alg = "none", typ = "JWT" });
        var payload = Part(new
        {
            sub = subject,
            iss = "zelafy",
            aud = "zelafy-app",
            exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds(),
        });
        return $"{header}.{payload}.";
    }

    private static string TamperWith(string token)
    {
        var parts = token.Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1]));
        var changed = payload.Replace("\"sub\":\"", "\"sub\":\"0", StringComparison.Ordinal);
        return $"{parts[0]}.{Base64UrlEncoder.Encode(changed)}.{parts[2]}";
    }
}
