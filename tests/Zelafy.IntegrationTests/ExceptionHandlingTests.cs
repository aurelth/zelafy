using Serilog.Events;

namespace Zelafy.IntegrationTests;

public class ExceptionHandlingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task AnUnhandledException_IsA500ProblemWithoutAnyInternalDetail()
    {
        var response = await _client.GetAs("/test/throw", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var text = await response.Content.ReadAsStringAsync();
        text.Should().Contain("internal.error").And.Contain("traceId");
        text.Should().NotContain("boom-marker").And.NotContain("InvalidOperationException").And.NotContain("   at ");
    }

    [Fact]
    public async Task AnUnhandledException_IsLoggedExactlyOnceAtError()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/throw", id);

        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        var withException = factory.Logs.OfRequest(id).Where(logEvent => logEvent.Exception is not null).ToList();
        var logged = withException.Should().ContainSingle().Which;
        logged.Level.Should().Be(LogEventLevel.Error);
        logged.Exception.Should().BeOfType<InvalidOperationException>();
        logged.Text("Route").Should().Be("/test/throw");
    }

    [Fact]
    public async Task TheTraceIdOfTheResponse_IsTheOneOfTheLog()
    {
        var id = TestClient.NewId();

        var response = await _client.GetAs("/test/throw", id);

        var traceId = (await response.JsonBody()).GetProperty("traceId").GetString();
        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.Exception is not null),
            "o log da exceção aparecer");
        factory.Logs.OfRequest(id).Where(logEvent => logEvent.Exception is not null)
            .Should().ContainSingle().Which.TraceId.ToString().Should().Be(traceId);
    }

    [Fact]
    public async Task ABadRequestException_IsA4xxLoggedAtInformationWithoutTheException()
    {
        var id = TestClient.NewId();

        var response = await _client.GetAs("/test/bad-request", id);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.JsonBody()).GetProperty("code").GetString().Should().Be("http.bad_request");
        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        var events = factory.Logs.OfRequest(id);
        events.Should().NotContain(logEvent => logEvent.Exception != null);
        events.Should().NotContain(logEvent => logEvent.Level >= LogEventLevel.Error);
        events.Single(logEvent => logEvent.Source() == "Zelafy.Api.Http.GlobalExceptionHandler")
            .Level.Should().Be(LogEventLevel.Information);
    }

    [Fact]
    public async Task AClientThatLeaves_IsNotAServerError()
    {
        var id = TestClient.NewId();
        var signal = factory.Services.GetRequiredService<SlowSignal>();
        using var cancellation = new CancellationTokenSource();

        var pending = _client.SendAs(HttpMethod.Get, "/test/slow", id, cancellationToken: cancellation.Token);
        await signal.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellation.CancelAsync();
        await FluentActions.Awaiting(() => pending).Should().ThrowAsync<OperationCanceledException>();

        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        var events = factory.Logs.OfRequest(id);
        events.Should().NotContain(logEvent => logEvent.Level >= LogEventLevel.Error);
        events.Single(logEvent => logEvent.IsRequestLog()).Text("StatusCode").Should().Be("499");
    }
}
