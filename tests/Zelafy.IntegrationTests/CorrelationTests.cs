namespace Zelafy.IntegrationTests;

public class CorrelationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ARequestWithoutTheHeader_GetsANewId()
    {
        var response = await _client.GetAsync("/api/version");

        response.CorrelationIdOf().Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task ASafeId_IsKeptAndEchoed()
    {
        var id = $"client-{TestClient.NewId()}";

        var response = await _client.GetAs("/api/version", id);

        response.CorrelationIdOf().Should().Be(id);
    }

    [Fact]
    public async Task AnId64CharactersLong_IsKept()
    {
        var id = new string('a', 64);

        var response = await _client.GetAs("/api/version", id);

        response.CorrelationIdOf().Should().Be(id);
    }

    [Theory]
    [InlineData("not a valid id")]
    [InlineData("semi;colon")]
    [InlineData("a,b")]
    public async Task AnUnsafeId_IsReplacedAndNeverLogged(string unsafeId)
    {
        var marker = $"{unsafeId}-{TestClient.NewId()}";

        var response = await _client.GetAs("/api/version", marker);

        var id = response.CorrelationIdOf();
        id.Should().NotBe(marker).And.MatchRegex("^[0-9a-f]{32}$");
        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        factory.Logs.Events.Select(logEvent => logEvent.Json()).Should().NotContain(json => json.Contains(unsafeId + "-"));
    }

    [Fact]
    public async Task AnIdLongerThan64Characters_IsReplaced()
    {
        var tooLong = new string('a', 65);

        var response = await _client.GetAs("/api/version", tooLong);

        response.CorrelationIdOf().Should().NotBe(tooLong).And.MatchRegex("^[0-9a-f]{32}$");
    }

    [Theory]
    [InlineData("/does-not-exist", HttpStatusCode.NotFound)]
    [InlineData("/test/throw", HttpStatusCode.InternalServerError)]
    public async Task TheHeaderIsAlsoOnErrorResponses(string path, HttpStatusCode expected)
    {
        var id = TestClient.NewId();

        var response = await _client.GetAs(path, id);

        response.StatusCode.Should().Be(expected);
        response.CorrelationIdOf().Should().Be(id);
    }

    [Fact]
    public async Task EveryLogEventOfTheRequest_CarriesTheId()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/result/ok", id);

        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        var sources = factory.Logs.OfRequest(id).Select(logEvent => logEvent.Source());
        sources.Should().Contain("Serilog.AspNetCore.RequestLoggingMiddleware");
        sources.Should().Contain(typeof(ProbeCommand).FullName);
    }
}
