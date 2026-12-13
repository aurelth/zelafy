using System.Diagnostics;
using OpenTelemetry.Metrics;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.IntegrationTests;

public class TelemetryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ARequestAndItsCommand_ShareOneTrace()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/test/result/ok", id);

        var server = await ServerSpanOf(id);
        server.GetTagItem("http.route").Should().Be("/test/result/{kind}");
        var command = factory.Traces.Single(span => span.Source.Name == CqrsTelemetry.Name && span.TraceId == server.TraceId);
        command.ParentSpanId.Should().Be(server.SpanId);
        command.GetTagItem(CqrsTelemetry.RequestNameTag).Should().Be("ProbeCommand");
    }

    [Fact]
    public async Task TheTraceIdOfAnErrorResponse_IsTheOneOfTheServerSpan()
    {
        var id = TestClient.NewId();

        var response = await _client.GetAs("/test/throw", id);

        var server = await ServerSpanOf(id);
        (await response.JsonBody()).GetProperty("traceId").GetString().Should().Be(server.TraceId.ToString());
    }

    [Fact]
    public async Task TheHealthCheck_IsNotTraced()
    {
        var health = TestClient.NewId();
        var version = TestClient.NewId();

        await _client.GetAs("/healthz", health);
        await _client.GetAs("/api/version", version);

        // Os rastros saem na ordem em que terminam: com o da segunda chamada já exportado, o da primeira também estaria.
        await ServerSpanOf(version);
        factory.Traces.Should().NotContain(span => (string?)span.GetTagItem("zelafy.correlation_id") == health);
    }

    [Fact]
    public async Task TheCqrsMeter_IsCollected()
    {
        await _client.GetAs("/test/result/ok", TestClient.NewId());

        factory.Services.GetRequiredService<MeterProvider>().ForceFlush();

        factory.Metrics.Should().Contain(metric => metric.Name == CqrsTelemetry.RequestCountName);
    }

    private async Task<Activity> ServerSpanOf(string correlationId)
    {
        bool IsIt(Activity span)
            => span.Kind == ActivityKind.Server && (string?)span.GetTagItem("zelafy.correlation_id") == correlationId;

        await Wait.Until(() => factory.Traces.ToArray().Any(IsIt), "o rastro da requisição ser exportado");
        return factory.Traces.ToArray().Single(IsIt);
    }
}
