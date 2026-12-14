using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace Zelafy.IntegrationTests;

/// <summary>
/// A API com limites pequenos (2 pedidos de código, 3 de confirmação e 4 das demais rotas, por endereço, com o balde
/// se recompondo em uma hora: uma ficha de volta a cada 30, 20 e 15 minutos) e dois proxies de confiança na frente,
/// como no servidor. Os pedidos usam um celular inválido, que a
/// validação recusa antes de qualquer acesso ao banco: o que se mede aqui é o limite, não o login.
/// </summary>
public sealed class RateLimitedApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimiting:AuthCode:PermitLimit", "2");
        builder.UseSetting("RateLimiting:AuthCode:Window", "01:00:00");
        builder.UseSetting("RateLimiting:AuthVerify:PermitLimit", "3");
        builder.UseSetting("RateLimiting:AuthVerify:Window", "01:00:00");
        builder.UseSetting("RateLimiting:AuthGeneral:PermitLimit", "4");
        builder.UseSetting("RateLimiting:AuthGeneral:Window", "01:00:00");
        builder.UseSetting("Http:ForwardedHeaders:ForwardLimit", "2");
        builder.UseSetting("Http:ForwardedHeaders:TrustedNetworks:0", "172.16.0.0/12");
    }
}

/// <summary>O mesmo desenho, mas com a API configurada para um proxy só na frente (o padrão quando nada é configurado).</summary>
public sealed class SingleProxyApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimiting:AuthCode:PermitLimit", "2");
        builder.UseSetting("RateLimiting:AuthCode:Window", "01:00:00");
        builder.UseSetting("Http:ForwardedHeaders:ForwardLimit", "1");
        builder.UseSetting("Http:ForwardedHeaders:TrustedNetworks:0", "172.16.0.0/12");
    }
}

public sealed class InvalidRateLimitApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimiting:AuthCode:PermitLimit", "0");
    }
}

public sealed class InvalidForwardedHeadersApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Http:ForwardedHeaders:TrustedNetworks:0", "0.0.0.0/0");
    }
}

public class RateLimitingTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    internal const string Proxy = "172.18.0.5";

    private const string Gateway = "172.18.0.1";

    private readonly HttpClient _client = factory.CreateClient();

    private static int _nextClient;

    /// <summary>Um endereço público novo por chamada: os testes dividem a mesma API e não podem dividir contador.</summary>
    internal static string NewClientAddress()
    {
        var n = Interlocked.Increment(ref _nextClient);
        return $"198.51.{(n >> 8) & 0xFF}.{n & 0xFF}";
    }

    internal static async Task<HttpResponseMessage> Send(
        HttpClient client,
        HttpMethod method,
        string path,
        string peer,
        string? forwardedFor = null,
        object? body = null,
        string? correlationId = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation(RemoteIpStartupFilter.Header, peer);
        if (forwardedFor is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        }

        if (correlationId is not null)
        {
            request.Headers.TryAddWithoutValidation(TestClient.CorrelationHeader, correlationId);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    internal static Task<HttpResponseMessage> RequestCode(HttpClient client, string peer, string? forwardedFor = null, string? correlationId = null)
        => Send(client, HttpMethod.Post, "/api/auth/code", peer, forwardedFor, new { phone = "abc" }, correlationId);

    private Task<HttpResponseMessage> RequestCode(string peer, string? forwardedFor = null) => RequestCode(_client, peer, forwardedFor);

    private Task<HttpResponseMessage> Verify(string peer)
        => Send(_client, HttpMethod.Post, "/api/auth/code/verify", peer, body: new { phone = "abc", code = "123456" });

    private static async Task AssertLimitedAsync(HttpResponseMessage response, int expectedWaitSeconds)
    {
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();

        // O tempo até a próxima ficha do balde (a janela de 1 hora dividida pelo limite da rota), não o de uma rota qualquer.
        var wait = response.Headers.RetryAfter!.Delta!.Value.TotalSeconds;
        wait.Should().BeInRange(expectedWaitSeconds * 0.9, expectedWaitSeconds);

        var body = await response.JsonBody();
        body.GetProperty("code").GetString().Should().Be("http.rate_limited");
        body.GetProperty("status").GetInt32().Should().Be(429);
        body.GetProperty("retryAfterSeconds").GetInt32().Should().Be((int)wait);
        body.GetProperty("traceId").GetString().Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task TheCodeRoute_RejectsTheRequestsOverTheLimit_WithA429ThatSaysHowLongToWait()
    {
        var client = NewClientAddress();

        (await RequestCode(client)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RequestCode(client)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await AssertLimitedAsync(await RequestCode(client), expectedWaitSeconds: 1800);
    }

    [Fact]
    public async Task AnotherAddress_IsNotAffectedByTheOneThatWasRejected()
    {
        var first = NewClientAddress();
        var second = NewClientAddress();
        for (var i = 0; i < 3; i++)
        {
            await RequestCode(first);
        }

        (await RequestCode(first)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await RequestCode(second)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BehindTheTrustedProxies_EachClientHasItsOwnCounter()
    {
        var first = NewClientAddress();
        var second = NewClientAddress();

        (await RequestCode(Proxy, $"{first}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RequestCode(Proxy, $"{first}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await AssertLimitedAsync(await RequestCode(Proxy, $"{first}, {Gateway}"), expectedWaitSeconds: 1800);

        (await RequestCode(Proxy, $"{second}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task APeerThatIsNotAProxy_CannotChooseItsAddressWithForwardedFor()
    {
        var peer = NewClientAddress();

        (await RequestCode(peer, NewClientAddress())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RequestCode(peer, NewClientAddress())).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await RequestCode(peer, NewClientAddress())).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AClientThatTriesToForgeTheChain_StillCountsAsItself()
    {
        // O cliente manda um X-Forwarded-For próprio; o nginx do servidor o substitui pelo IP real, então a cadeia que
        // chega à API é "IP real, proxy". Mesmo que algo na frente deixasse passar uma entrada a mais, só as 2 da
        // direita são lidas, e a da esquerda (a forjada) é ignorada.
        var client = NewClientAddress();

        (await RequestCode(Proxy, $"1.2.3.4, {client}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RequestCode(Proxy, $"5.6.7.8, {client}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await RequestCode(Proxy, $"9.9.9.9, {client}, {Gateway}")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AMalformedForwardedFor_FromAProxy_IsIgnored_AndTheRequestStillAnswers()
    {
        var response = await RequestCode(Proxy, "isto não é um endereço");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TheVerifyRoute_HasItsOwnCounter_AndItsOwnLimit()
    {
        var client = NewClientAddress();
        for (var i = 0; i < 3; i++)
        {
            await RequestCode(client);
        }

        (await RequestCode(client)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        for (var i = 0; i < 3; i++)
        {
            (await Verify(client)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "pedir código não gasta o contador de confirmar");
        }

        await AssertLimitedAsync(await Verify(client), expectedWaitSeconds: 1200);
    }

    [Fact]
    public async Task TheOtherAuthRoutes_ShareOneGeneralCounter()
    {
        var client = NewClientAddress();

        (await Send(_client, HttpMethod.Post, "/api/auth/refresh", client)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Send(_client, HttpMethod.Post, "/api/auth/refresh", client)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Send(_client, HttpMethod.Post, "/api/auth/logout", client)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Send(_client, HttpMethod.Get, "/api/auth/me", client)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await AssertLimitedAsync(await Send(_client, HttpMethod.Post, "/api/auth/refresh", client), expectedWaitSeconds: 900);
        await AssertLimitedAsync(await Send(_client, HttpMethod.Get, "/api/auth/me", client), expectedWaitSeconds: 900);
    }

    [Fact]
    public async Task TheCodeRoute_DoesNotSpendTheGeneralCounter()
    {
        var client = NewClientAddress();
        await RequestCode(client);
        await RequestCode(client);

        for (var i = 0; i < 4; i++)
        {
            (await Send(_client, HttpMethod.Post, "/api/auth/refresh", client)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/api/version")]
    public async Task TheRoutesOutsideAuth_AreNeverLimited(string path)
    {
        var client = NewClientAddress();

        for (var i = 0; i < 12; i++)
        {
            (await Send(_client, HttpMethod.Get, path, client)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Ipv6Clients_OfTheSameSlash64_ShareTheCounter()
    {
        var prefix = $"2001:db8:{Guid.NewGuid().ToString("N")[..4]}:{Guid.NewGuid().ToString("N")[..4]}";

        (await RequestCode($"{prefix}::1")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RequestCode($"{prefix}:1:2:3:4")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await RequestCode($"{prefix}:ffff:ffff:ffff:ffff")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Ipv6Clients_OfDifferentSlash64s_HaveSeparateCounters()
    {
        var prefix = $"2001:db8:{Guid.NewGuid().ToString("N")[..4]}";

        for (var i = 0; i < 3; i++)
        {
            await RequestCode($"{prefix}:1::1");
        }

        (await RequestCode($"{prefix}:2::1")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ARejection_IsLoggedWithThePolicyAndTheRoute_AndNeverWithTheAddress()
    {
        var client = NewClientAddress();
        var correlationId = TestClient.NewId();
        await RequestCode(_client, client);
        await RequestCode(_client, client);

        var rejected = await RequestCode(_client, client, correlationId: correlationId);

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var events = factory.Logs.OfRequest(correlationId);
        var rejection = events.Should().ContainSingle(logEvent => logEvent.Properties.ContainsKey("Policy")).Subject;
        rejection.Text("Policy").Should().Be("auth-code");
        rejection.Text("Route").Should().Be("/api/auth/code");
        events.Select(logEvent => logEvent.Json()).Should().OnlyContain(json => !json.Contains(client));
    }
}

public class SingleProxyRateLimitingTests(SingleProxyApiFactory factory) : IClassFixture<SingleProxyApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task WithOneProxyConfigured_ATwoProxyChainTakesTheGatewayForTheClient_SoTheClientsShareACounter()
    {
        // Mostra por que o ForwardLimit tem de ser igual ao desenho real: com 1 na frente de 2 proxies, o "cliente" que
        // a API enxerga é o IP do primeiro proxy, igual para todos. É o que o teste de dois proxies, acima, evita.
        var first = RateLimitingTests.NewClientAddress();
        var second = RateLimitingTests.NewClientAddress();

        (await RateLimitingTests.RequestCode(_client, RateLimitingTests.Proxy, $"{first}, 172.18.0.1")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await RateLimitingTests.RequestCode(_client, RateLimitingTests.Proxy, $"{second}, 172.18.0.1")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);

        (await RateLimitingTests.RequestCode(_client, RateLimitingTests.Proxy, $"{first}, 172.18.0.1")).StatusCode
            .Should().Be(HttpStatusCode.TooManyRequests);
    }
}

public class RateLimitingStartupTests
{
    [Fact]
    public void ABadRateLimitSetting_StopsTheApiFromStarting_AndNamesTheKey()
    {
        using var factory = new InvalidRateLimitApiFactory();

        var act = () => factory.CreateClient();

        act.Should().Throw<OptionsValidationException>().Which.Failures
            .Should().ContainSingle().Which.Should().Contain("RateLimiting:AuthCode:PermitLimit");
    }

    [Fact]
    public void ATrustedNetworkOfTheWholeInternet_StopsTheApiFromStarting_AndNamesTheKey()
    {
        using var factory = new InvalidForwardedHeadersApiFactory();

        var act = () => factory.CreateClient();

        act.Should().Throw<OptionsValidationException>().Which.Failures
            .Should().ContainSingle().Which.Should().Contain("Http:ForwardedHeaders:TrustedNetworks:0");
    }
}
