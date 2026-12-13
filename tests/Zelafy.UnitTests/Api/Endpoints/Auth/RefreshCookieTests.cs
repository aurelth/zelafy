using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Zelafy.Api.Endpoints.Auth;

namespace Zelafy.UnitTests.Api.Endpoints.Auth;

public class RefreshCookieTests
{
    private static readonly DateTimeOffset Expiry = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static (DefaultHttpContext Context, SetCookieHeaderValue Cookie) Written(Action<HttpResponse> act)
    {
        var context = new DefaultHttpContext();
        act(context.Response);
        var header = context.Response.Headers.SetCookie.Single()!;
        return (context, SetCookieHeaderValue.Parse(header));
    }

    [Fact]
    public void TheCookie_IsHttpOnlySecureAndSameSiteStrict()
    {
        var (_, cookie) = Written(response => RefreshCookie.Write(response, "token-abc", Expiry));

        cookie.Name.Value.Should().Be("zelafy_refresh");
        cookie.Value.Value.Should().Be("token-abc");
        cookie.HttpOnly.Should().BeTrue("o JavaScript da página nunca pode ler o refresh token");
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
    }

    [Fact]
    public void TheCookie_IsRestrictedToTheAuthenticationRoutes()
    {
        var (_, cookie) = Written(response => RefreshCookie.Write(response, "token-abc", Expiry));

        cookie.Path.Value.Should().Be("/api/auth");
    }

    [Fact]
    public void TheCookie_ExpiresWhenTheRefreshTokenDoes()
    {
        var (_, cookie) = Written(response => RefreshCookie.Write(response, "token-abc", Expiry));

        cookie.Expires.Should().Be(Expiry);
    }

    [Fact]
    public void Clearing_UsesTheSameNameAndPath_AndExpiresInThePast()
    {
        var (_, cookie) = Written(RefreshCookie.Clear);

        cookie.Name.Value.Should().Be("zelafy_refresh");
        cookie.Value.Value.Should().BeEmpty();
        cookie.Path.Value.Should().Be("/api/auth", "um cookie só é apagado se o Path bater com o que foi gravado");
        cookie.Expires.Should().BeBefore(DateTimeOffset.UtcNow);
        cookie.HttpOnly.Should().BeTrue();
        cookie.Secure.Should().BeTrue();
        cookie.SameSite.Should().Be(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
    }

    [Fact]
    public void Reading_ReturnsTheTokenFromTheRequestCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "outro=1; zelafy_refresh=token-abc";

        RefreshCookie.Read(context.Request).Should().Be("token-abc");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("outro=1")]
    [InlineData("zelafy_refresh=")]
    [InlineData("zelafy_refresh=%20")]
    public void Reading_WithoutAUsableCookie_ReturnsNull(string? header)
    {
        var context = new DefaultHttpContext();
        if (header is not null)
        {
            context.Request.Headers.Cookie = header;
        }

        RefreshCookie.Read(context.Request).Should().BeNull();
    }

    [Fact]
    public void TheCookie_RefusesNullArguments()
    {
        var context = new DefaultHttpContext();

        var read = () => RefreshCookie.Read(null!);
        var write = () => RefreshCookie.Write(null!, "x", Expiry);
        var clear = () => RefreshCookie.Clear(null!);

        read.Should().Throw<ArgumentNullException>();
        write.Should().Throw<ArgumentNullException>();
        clear.Should().Throw<ArgumentNullException>();
        context.Response.Headers.SetCookie.Should().BeEmpty();
    }
}
