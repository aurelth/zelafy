using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class JwtAccessTokensTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static readonly User Someone = User.Register(
        Guid.Parse("6f1b7f4e-0c3a-4f58-9a52-0e6a1d2b3c4d"),
        PhoneNumber.Create(IdentityWorld.Phone).Value,
        Now);

    private static User WithProfile(params UserRole[] roles)
    {
        var user = User.Register(Someone.Id, Someone.Phone, Now);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, roles[0], "v1", Now);

        // O primeiro papel é o de partida; os demais são dados depois, como o Admin é dado na vida real.
        foreach (var other in roles.Skip(1))
        {
            user.GrantRole(other);
        }

        return user;
    }

    private static JwtOptions Options(string? key = null, string audience = "zelafy-app", string issuer = "zelafy")
        => new() { SigningKey = key ?? TestKeys.JwtSigningKey, Audience = audience, Issuer = issuer };

    private static JwtAccessTokens Tokens(JwtOptions? options = null)
        => new(Microsoft.Extensions.Options.Options.Create(options ?? Options()));

    private static TokenValidationParameters Parameters(JwtOptions options, DateTimeOffset? validAt = null) => new()
    {
        ValidIssuer = options.Issuer,
        ValidAudience = options.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(options.KeyBytes()),
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        LifetimeValidator = (notBefore, expires, _, _) =>
        {
            var at = (validAt ?? Now).UtcDateTime;
            return notBefore <= at && at < expires;
        },
    };

    private static Task<TokenValidationResult> Validate(string token, JwtOptions options, DateTimeOffset? validAt = null)
        => new JsonWebTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(token, Parameters(options, validAt));

    [Fact]
    public async Task TheToken_ValidatesWithTheSameKeyIssuerAndAudience()
    {
        var issued = Tokens().Issue(Someone, Now);

        var result = await Validate(issued.Value, Options());

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task TheToken_IsRejectedWithAnotherKey()
    {
        var issued = Tokens().Issue(Someone, Now);

        var result = await Validate(issued.Value, Options(TestKeys.AnotherJwtSigningKey));

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task TheToken_IsRejectedForAnotherAudienceOrIssuer()
    {
        var issued = Tokens().Issue(Someone, Now);

        (await Validate(issued.Value, Options(audience: "outro-app"))).IsValid.Should().BeFalse();
        (await Validate(issued.Value, Options(issuer: "outro-emissor"))).IsValid.Should().BeFalse();
    }

    [Fact]
    public void TheToken_CarriesTheUserAsSubject_AndAUniqueId()
    {
        var first = new JsonWebToken(Tokens().Issue(Someone, Now).Value);
        var second = new JsonWebToken(Tokens().Issue(Someone, Now).Value);

        first.Subject.Should().Be("6f1b7f4e-0c3a-4f58-9a52-0e6a1d2b3c4d");
        first.Id.Should().NotBeNullOrWhiteSpace();
        first.Id.Should().NotBe(second.Id, "cada token tem o seu jti, para dar para revogar um só");
    }

    [Fact]
    public void TheToken_ExpiresAfterTheConfiguredLifetime_AndTheResultSaysSo()
    {
        var options = Options();
        options.AccessTokenLifetime = TimeSpan.FromMinutes(7);

        var issued = Tokens(options).Issue(Someone, Now);
        var token = new JsonWebToken(issued.Value);

        issued.ExpiresAt.Should().Be(Now.AddMinutes(7));
        new DateTimeOffset(token.ValidTo).Should().Be(Now.AddMinutes(7));
        new DateTimeOffset(token.ValidFrom).Should().Be(Now);
        token.IssuedAt.Should().Be(Now.UtcDateTime);
    }

    [Fact]
    public async Task TheToken_NoLongerValidatesAfterItExpires()
    {
        var issued = Tokens().Issue(Someone, Now);

        (await Validate(issued.Value, Options(), Now.AddMinutes(14))).IsValid.Should().BeTrue();
        (await Validate(issued.Value, Options(), Now.AddMinutes(15))).IsValid.Should().BeFalse();
    }

    [Fact]
    public void TheToken_IsSignedWithHs256()
    {
        var token = new JsonWebToken(Tokens().Issue(Someone, Now).Value);

        token.Alg.Should().Be(SecurityAlgorithms.HmacSha256);
    }

    [Fact]
    public void TheToken_HoldsNoPersonalData()
    {
        var issued = Tokens().Issue(Someone, Now);
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(issued.Value.Split('.')[1]));

        payload.Should().NotContain("5547991234567");
        payload.Should().NotContain("99123");
        payload.Should().NotContain("phone");
        new JsonWebToken(issued.Value).Claims.Select(claim => claim.Type).Should()
            .BeEquivalentTo(["iss", "aud", "sub", "jti", "iat", "nbf", "exp"]);
    }

    [Fact]
    public async Task ATokenWithTheAlgorithmNone_IsNotAccepted()
    {
        var header = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var payload = Base64UrlEncoder.Encode(
            $"{{\"sub\":\"{Someone.Id:D}\",\"iss\":\"zelafy\",\"aud\":\"zelafy-app\",\"exp\":{Now.AddMinutes(5).ToUnixTimeSeconds()}}}");

        var result = await Validate($"{header}.{payload}.", Options());

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task ATamperedPayload_IsNotAccepted()
    {
        var parts = Tokens().Issue(Someone, Now).Value.Split('.');
        var forged = Base64UrlEncoder.Encode(
            $"{{\"sub\":\"{Guid.NewGuid():D}\",\"iss\":\"zelafy\",\"aud\":\"zelafy-app\",\"exp\":{Now.AddMinutes(5).ToUnixTimeSeconds()}}}");

        var result = await Validate($"{parts[0]}.{forged}.{parts[2]}", Options());

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void TheIssuer_RefusesANullUser()
    {
        var act = () => Tokens().Issue(null!, Now);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WithAnInvalidKey_TheIssuerCannotBeBuilt()
    {
        var act = () => Tokens(Options("curta"));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AUserWithoutRoles_GetsNoRoleClaim()
    {
        var token = new JsonWebToken(Tokens().Issue(Someone, Now).Value);

        token.Claims.Should().NotContain(claim => claim.Type == "role");
    }

    [Theory]
    [InlineData(UserRole.Client, "client")]
    [InlineData(UserRole.Professional, "professional")]
    public void TheRoleOfTheUser_TravelsAsARoleClaim(UserRole role, string code)
    {
        var token = new JsonWebToken(Tokens().Issue(WithProfile(role), Now).Value);

        token.Claims.Where(claim => claim.Type == "role").Select(claim => claim.Value).Should().Equal(code);
    }

    [Fact]
    public void AnAdmin_TravelsWithBothRoleClaims_SoThePanelAndTheRestKeepWorking()
    {
        var token = new JsonWebToken(Tokens().Issue(WithProfile(UserRole.Client, UserRole.Admin), Now).Value);

        token.Claims.Where(claim => claim.Type == "role").Select(claim => claim.Value).Should().Equal("client", "admin");
    }

    [Fact]
    public void TheRoleClaimName_IsTheOneTheApiValidatesWith()
    {
        Zelafy.SharedKernel.Security.AccessTokenClaims.Role.Should().Be("role");
    }

    [Fact]
    public void TheToken_NeverCarriesTheNameOrThePhone_EvenWithAProfile()
    {
        var issued = Tokens().Issue(WithProfile(UserRole.Professional), Now);
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(issued.Value.Split('.')[1]));

        payload.Should().NotContain("Maria").And.NotContain("Souza").And.NotContain("5547991234567").And.NotContain("name");
        new JsonWebToken(issued.Value).Claims.Select(claim => claim.Type).Should()
            .BeEquivalentTo(["iss", "aud", "sub", "jti", "iat", "nbf", "exp", "role"]);
    }
}
