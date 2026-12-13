namespace Zelafy.IntegrationTests;

public class HealthAndVersionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Healthz_AnswersOkWithoutCaching()
    {
        var response = await _client.GetAs("/healthz", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/plain");
        (await response.Content.ReadAsStringAsync()).Should().Be("ok");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Version_ReportsTheVersionThatTheDeployFilled()
    {
        var response = await _client.GetAs("/api/version", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await response.JsonBody()).GetProperty("version").GetString().Should().Be(ApiFactory.Version);
    }
}
