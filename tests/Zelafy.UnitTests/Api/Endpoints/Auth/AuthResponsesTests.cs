using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.Api.Http;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Application.Features.DirectLogin;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.UnitTests.Api.Http;

namespace Zelafy.UnitTests.Api.Endpoints.Auth;

public class AuthResponsesTests
{
    private static readonly DateTimeOffset AccessExpiry = new(2026, 12, 13, 12, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RefreshExpiry = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly SessionTokens Tokens = new("access-xyz", AccessExpiry, "refresh-abc", RefreshExpiry);

    private readonly ServiceProvider _services = HttpHarness.Services();

    private async Task<(DefaultHttpContext Context, JsonElement? Body)> Run(Func<HttpContext, IResult> make)
    {
        var context = HttpHarness.NewContext(_services, "POST", "/api/auth/x");
        await make(context).ExecuteAsync(context);
        return (context, HttpHarness.BodyOf(context));
    }

    private static LoginCodeVerification Accepted(Session session)
        => new(LoginCodeVerificationStatus.Accepted, 0, 0, session);

    private static string? SetCookie(HttpContext context) => context.Response.Headers.SetCookie.SingleOrDefault();

    [Fact]
    public async Task AnUnknownDirectLoginStatus_IsABugThatShows()
    {
        var act = () => Run(context => AuthResponses.ForDirectLogin(new DirectLoginResult((DirectLoginStatus)99, null), context.Response));

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ACodeSent_IsAnOkWithTheMaskedPhoneAndTheResendWait()
    {
        var (context, body) = await Run(_ => AuthResponses.ForCodeRequest(
            new LoginCodeRequest(LoginCodeRequestStatus.Sent, 60, "(47) *****-4567", 2)));

        context.Response.StatusCode.Should().Be(200);
        body!.Value.GetProperty("maskedPhone").GetString().Should().Be("(47) *****-4567");
        body.Value.GetProperty("resendAfterSeconds").GetInt32().Should().Be(60);
        body.Value.GetProperty("requestsLeft").GetInt32().Should().Be(2);
    }

    [Theory]
    [InlineData(LoginCodeRequestStatus.WaitToResend, 429, "identity.code.wait_to_resend")]
    [InlineData(LoginCodeRequestStatus.TooManyRequests, 429, "identity.code.too_many_requests")]
    [InlineData(LoginCodeRequestStatus.Locked, 429, "identity.login.locked")]
    // O teto de SMS é do sistema, não de quem pediu: 503, não 429 (o cliente não passou de limite nenhum).
    [InlineData(LoginCodeRequestStatus.HourlySmsLimitReached, 503, "identity.sms.limit_reached")]
    [InlineData(LoginCodeRequestStatus.DailySmsLimitReached, 503, "identity.sms.limit_reached")]
    [InlineData(LoginCodeRequestStatus.SmsBusy, 503, "identity.sms.busy")]
    public async Task ARefusedCodeRequest_CarriesTheWaitInTheHeaderAndTheBody_WithoutTheNumber(
        LoginCodeRequestStatus status,
        int httpStatus,
        string code)
    {
        var (context, body) = await Run(_ => AuthResponses.ForCodeRequest(new LoginCodeRequest(status, 42, "(47) *****-4567")));

        context.Response.StatusCode.Should().Be(httpStatus);
        context.Response.Headers.RetryAfter.ToString().Should().Be("42");
        body!.Value.GetProperty("code").GetString().Should().Be(code);
        body.Value.GetProperty("retryAfterSeconds").GetInt32().Should().Be(42);
        body.Value.GetRawText().Should().NotContain("4567", "a resposta de erro não repete o celular");
        SetCookie(context).Should().BeNull();
    }

    [Fact]
    public async Task AnAcceptedCode_OpensTheSession_WithTheRefreshTokenOnlyInTheCookie()
    {
        var userId = Guid.NewGuid();
        var verification = Accepted(new Session(userId, true, false, Tokens));

        var (context, body) = await Run(ctx => AuthResponses.ForVerification(verification, ctx.Response));

        context.Response.StatusCode.Should().Be(200);
        body!.Value.GetProperty("userId").GetGuid().Should().Be(userId);
        body.Value.GetProperty("isNewUser").GetBoolean().Should().BeTrue();
        body.Value.GetProperty("accessToken").GetString().Should().Be("access-xyz");
        body.Value.GetProperty("accessTokenExpiresAt").GetDateTimeOffset().Should().Be(AccessExpiry);
        body.Value.GetRawText().Should().NotContain("refresh-abc", "o refresh token só viaja no cookie HttpOnly");
        var cookie = SetCookieHeaderValue.Parse(SetCookie(context)!);
        cookie.Value.Value.Should().Be("refresh-abc");
        cookie.Expires.Should().Be(RefreshExpiry);
    }

    [Fact]
    public async Task AWrongCode_Is400WithTheAttemptsLeft_AndNoCookie()
    {
        var verification = new LoginCodeVerification(LoginCodeVerificationStatus.Rejected, 2, 0, null);

        var (context, body) = await Run(ctx => AuthResponses.ForVerification(verification, ctx.Response));

        context.Response.StatusCode.Should().Be(400);
        body!.Value.GetProperty("code").GetString().Should().Be("identity.code.rejected");
        body.Value.GetProperty("attemptsLeft").GetInt32().Should().Be(2);
        context.Response.Headers.ContainsKey("Retry-After").Should().BeFalse();
        SetCookie(context).Should().BeNull();
    }

    [Fact]
    public async Task AnExpiredCode_Is400_AndNoCookie()
    {
        var verification = new LoginCodeVerification(LoginCodeVerificationStatus.Expired, 0, 0, null);

        var (context, body) = await Run(ctx => AuthResponses.ForVerification(verification, ctx.Response));

        context.Response.StatusCode.Should().Be(400);
        body!.Value.GetProperty("code").GetString().Should().Be("identity.code.expired");
        body.Value.TryGetProperty("attemptsLeft", out _).Should().BeFalse();
        SetCookie(context).Should().BeNull();
    }

    [Fact]
    public async Task ALockedPhone_Is429WithTheWait_AndNoCookie()
    {
        var verification = new LoginCodeVerification(LoginCodeVerificationStatus.Locked, 0, 900, null);

        var (context, body) = await Run(ctx => AuthResponses.ForVerification(verification, ctx.Response));

        context.Response.StatusCode.Should().Be(429);
        context.Response.Headers.RetryAfter.ToString().Should().Be("900");
        body!.Value.GetProperty("code").GetString().Should().Be("identity.login.locked");
        SetCookie(context).Should().BeNull();
    }

    [Fact]
    public async Task ARefreshedSession_RotatesTheCookie_AndReturnsOnlyTheAccessToken()
    {
        var refresh = new SessionRefresh(SessionRefreshStatus.Refreshed, Tokens);

        var (context, body) = await Run(ctx => AuthResponses.ForRefresh(refresh, ctx.Response));

        context.Response.StatusCode.Should().Be(200);
        body!.Value.GetProperty("accessToken").GetString().Should().Be("access-xyz");
        body.Value.GetRawText().Should().NotContain("refresh-abc");
        SetCookieHeaderValue.Parse(SetCookie(context)!).Value.Value.Should().Be("refresh-abc");
    }

    [Fact]
    public async Task ARejectedRefresh_Is401_AndClearsTheCookie()
    {
        var refresh = new SessionRefresh(SessionRefreshStatus.Rejected, null);

        var (context, body) = await Run(ctx => AuthResponses.ForRefresh(refresh, ctx.Response));

        context.Response.StatusCode.Should().Be(401);
        body!.Value.GetProperty("code").GetString().Should().Be("identity.session.invalid");
        var cookie = SetCookieHeaderValue.Parse(SetCookie(context)!);
        cookie.Value.Value.Should().BeEmpty();
        cookie.Expires.Should().BeBefore(DateTimeOffset.UtcNow);
    }

    [Fact]
    public void AnUnknownStatus_IsNotSilentlyTreatedAsSuccess()
    {
        var request = () => AuthResponses.ForCodeRequest(new LoginCodeRequest((LoginCodeRequestStatus)99, 0, string.Empty));
        var verification = () => AuthResponses.ForVerification(
            new LoginCodeVerification((LoginCodeVerificationStatus)99, 0, 0, null), new DefaultHttpContext().Response);

        request.Should().Throw<InvalidOperationException>();
        verification.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheLoginAnswer_SaysWhetherTheSignUpIsComplete(bool complete)
    {
        var verification = Accepted(new Session(Guid.NewGuid(), false, complete, Tokens));

        var (_, body) = await Run(ctx => AuthResponses.ForVerification(verification, ctx.Response));

        body!.Value.GetProperty("profileComplete").GetBoolean().Should().Be(complete);
        body.Value.GetProperty("isNewUser").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ACompletedProfile_Is200WithThePersonAndTheNewAccessToken_AndNoCookie()
    {
        var userId = Guid.NewGuid();
        var user = new CurrentUser(
            userId, "(47) 9****-4567", "Maria Souza", ["professional"], true, new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero), null, false);
        var completed = new CompletedProfile(user, "access-new", AccessExpiry);

        var (context, body) = await Run(_ => AuthResponses.ForCompletedProfile(completed));

        context.Response.StatusCode.Should().Be(200);
        var shown = body!.Value.GetProperty("user");
        shown.GetProperty("id").GetGuid().Should().Be(userId);
        shown.GetProperty("name").GetString().Should().Be("Maria Souza");
        shown.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).Should().Equal("professional");
        shown.GetProperty("profileComplete").GetBoolean().Should().BeTrue();
        shown.GetProperty("maskedPhone").GetString().Should().Be("(47) 9****-4567");
        body.Value.GetProperty("accessToken").GetString().Should().Be("access-new");
        body.Value.GetProperty("accessTokenExpiresAt").GetDateTimeOffset().Should().Be(AccessExpiry);
        SetCookie(context).Should().BeNull("a sessão é a mesma: o refresh token não muda");
    }
}

public class ProblemHttpResultTests
{
    private readonly ServiceProvider _services = HttpHarness.Services();

    [Fact]
    public async Task WithoutAWait_NoRetryAfterIsSent()
    {
        var context = HttpHarness.NewContext(_services);

        await new ProblemHttpResult(400, "x.y", "detalhe").ExecuteAsync(context);

        context.Response.StatusCode.Should().Be(400);
        context.Response.Headers.ContainsKey("Retry-After").Should().BeFalse();
        var body = HttpHarness.BodyOf(context)!.Value;
        body.GetProperty("code").GetString().Should().Be("x.y");
        body.GetProperty("detail").GetString().Should().Be("detalhe");
        body.TryGetProperty("retryAfterSeconds", out _).Should().BeFalse();
        body.TryGetProperty("attemptsLeft", out _).Should().BeFalse();
    }

    [Fact]
    public async Task AZeroWait_IsStillReported()
    {
        var context = HttpHarness.NewContext(_services);

        await new ProblemHttpResult(429, "x.y", "detalhe", retryAfterSeconds: 0).ExecuteAsync(context);

        context.Response.Headers.RetryAfter.ToString().Should().Be("0");
    }

    [Fact]
    public async Task ZeroAttemptsLeft_IsStillReported()
    {
        var context = HttpHarness.NewContext(_services);

        await new ProblemHttpResult(400, "x.y", "detalhe", attemptsLeft: 0).ExecuteAsync(context);

        HttpHarness.BodyOf(context)!.Value.GetProperty("attemptsLeft").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task TheResult_RefusesANullContext()
    {
        var act = () => new ProblemHttpResult(400, "x.y", "detalhe").ExecuteAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
