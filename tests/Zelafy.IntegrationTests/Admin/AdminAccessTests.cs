using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Domain;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Security;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Admin;

/// <summary>
/// O painel administrativo pela API de verdade (o mesmo Program), sem banco: o token é o que o login emitiria para
/// cada tipo de pessoa, assinado com a chave de teste. A conferência de quem entra é do servidor, nunca da tela:
/// sem token é 401, com token sem o papel de Admin é 403, só o Admin passa.
/// </summary>
public class AdminAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string AccessPath = "/api/admin/access";

    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private readonly HttpClient _client = factory.CreateClient();

    private static string TokenOf(params UserRole[] roles)
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, roles[0], "v1", Now);

        foreach (var other in roles.Skip(1))
        {
            user.GrantRole(other);
        }

        var options = Options.Create(new JwtOptions { SigningKey = TestKeys.JwtSigningKey });
        return new JwtAccessTokens(options).Issue(user, Now).Value;
    }

    private async Task<HttpResponseMessage> Access(string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, AccessPath);
        request.Headers.TryAddWithoutValidation(TestClient.CorrelationHeader, TestClient.NewId());

        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        }

        return await _client.SendAsync(request);
    }

    [Fact]
    public async Task WithoutALogin_ThePanelAnswers401()
    {
        var response = await Access(token: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WithAMadeUpToken_ThePanelAnswers401()
    {
        var response = await Access("isto.nao.e-um-token");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.Client)]
    [InlineData(UserRole.Professional)]
    public async Task AClientOrAProfessional_IsRefusedWith403(UserRole role)
    {
        var response = await Access(TokenOf(role));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AnAdmin_GetsIn_WithNoBody_AndNothingIsCached()
    {
        var response = await Access(TokenOf(UserRole.Client, UserRole.Admin));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task ARoleNamedAdminThatSomeoneForgedWithTheWrongKey_IsRefusedWith401()
    {
        var user = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Now);
        user.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "v1", Now);
        user.GrantRole(UserRole.Admin);
        var otherKey = Options.Create(new JwtOptions { SigningKey = TestKeys.AnotherJwtSigningKey });

        var response = await Access(new JwtAccessTokens(otherKey).Issue(user, Now).Value);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EveryRouteUnderTheAdminGroup_RequiresTheAdminPolicy()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("/api/admin", StringComparison.Ordinal))
            .ToList();

        endpoints.Should().NotBeEmpty("uma regra que não acha nenhuma rota passaria no vazio");
        endpoints.Should().OnlyContain(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy == "admin"));
    }
}
