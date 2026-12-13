using Serilog.Events;

namespace Zelafy.IntegrationTests;

public class RequestLoggingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ARequest_IsLoggedOnceWithMethodRouteStatusAndDuration()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/api/version", id);

        var logged = await RequestLogOf(id);
        logged.Level.Should().Be(LogEventLevel.Information);
        logged.Text("RequestMethod").Should().Be("GET");
        logged.Text("RequestRoute").Should().Be("/api/version");
        logged.Text("StatusCode").Should().Be("200");
        ((ScalarValue)logged.Properties["Elapsed"]).Value.Should().BeOfType<double>().Which.Should().BeGreaterThanOrEqualTo(0);
        factory.Logs.OfRequest(id).Count(logEvent => logEvent.IsRequestLog()).Should().Be(1);
    }

    [Fact]
    public async Task TheHealthCheck_IsLoggedOnlyAtDebug()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/healthz", id);

        (await RequestLogOf(id)).Level.Should().Be(LogEventLevel.Debug);
    }

    [Fact]
    public async Task AClientError_IsLoggedAtInformation()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/does-not-exist", id);

        var logged = await RequestLogOf(id);
        logged.Level.Should().Be(LogEventLevel.Information);
        logged.Text("StatusCode").Should().Be("404");
    }

    [Fact]
    public async Task AServerError_IsLoggedAtError()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/throw", id);

        var logged = await RequestLogOf(id);
        logged.Level.Should().Be(LogEventLevel.Error);
        logged.Text("StatusCode").Should().Be("500");
    }

    [Fact]
    public async Task TheRealPathAndTheQueryString_NeverReachTheLog()
    {
        var id = TestClient.NewId();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/orders/order-77889?token=top-secret-value");
        request.Headers.TryAddWithoutValidation(TestClient.CorrelationHeader, id);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer top-secret-value");

        await _client.SendAsync(request);

        var logged = await RequestLogOf(id);
        logged.Text("RequestRoute").Should().Be("/test/orders/{id}");
        var events = factory.Logs.OfRequest(id);
        events.Select(logEvent => logEvent.Json()).Should().NotContain(
            json => json.Contains("order-77889") || json.Contains("top-secret-value"));
        events.SelectMany(logEvent => logEvent.Properties.Keys).Should().NotContain(["RequestPath", "RequestId", "ConnectionId"]);
    }

    [Fact]
    public async Task AnUnknownRoute_IsLoggedAsUnmatchedWithoutItsPath()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/wp-login-4521.php", id);

        var logged = await RequestLogOf(id);
        logged.Text("RequestRoute").Should().Be("unmatched");
        factory.Logs.OfRequest(id).Select(logEvent => logEvent.Json()).Should().NotContain(json => json.Contains("wp-login-4521"));
    }

    [Fact]
    public async Task EveryEventOfTheRequest_CarriesApplicationEnvironmentAndVersion()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/result/ok", id);

        await RequestLogOf(id);
        var events = factory.Logs.OfRequest(id);
        events.Should().HaveCountGreaterThan(1);
        events.Should().OnlyContain(logEvent => logEvent.Text("Application") == "Zelafy.Api");
        events.Should().OnlyContain(logEvent => logEvent.Text("Environment") == "Testing");
        events.Should().OnlyContain(logEvent => logEvent.Text("Version") == ApiFactory.Version);
    }

    [Fact]
    public async Task TheCqrsEventAndTheRequestLog_ShareTheTraceId()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/result/ok", id);

        var request = await RequestLogOf(id);
        var command = factory.Logs.OfRequest(id).Single(logEvent => logEvent.Source() == typeof(ProbeCommand).FullName);
        command.Text("Request").Should().Be("ProbeCommand");
        request.TraceId.Should().NotBeNull();
        command.TraceId.Should().Be(request.TraceId);
    }

    private async Task<LogEvent> RequestLogOf(string correlationId)
    {
        await Wait.Until(
            () => factory.Logs.OfRequest(correlationId).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        return factory.Logs.OfRequest(correlationId).Single(logEvent => logEvent.IsRequestLog());
    }
}
