using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Zelafy.Api.Http;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Api.Http;

public class GlobalExceptionHandlerTests
{
    // Contrato com os painéis e alertas: o id de cada tipo de evento.
    private const int UnhandledEvent = 2001;
    private const int ClientErrorEvent = 2002;

    private readonly IServiceProvider _services = HttpHarness.Services();
    private readonly LogSink _sink = new();

    [Fact]
    public async Task TryHandle_OfAnUnexpectedException_Answers500WithoutLeakingAnything()
    {
        var context = HttpHarness.NewContext(_services);

        var handled = await Handler().TryHandleAsync(context, new InvalidOperationException("db password is hunter2"), default);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(500);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        var body = HttpHarness.BodyOf(context)!.Value;
        body.GetProperty("code").GetString().Should().Be("internal.error");
        body.GetProperty("traceId").GetString().Should().NotBeNullOrWhiteSpace();
        body.ToString().Should().NotContain("hunter2").And.NotContain("InvalidOperationException");
    }

    [Fact]
    public async Task TryHandle_OfAnUnexpectedException_LogsItOnceAtErrorWithTheException()
    {
        var context = HttpHarness.NewContext(_services, "POST");
        var exception = new InvalidOperationException("boom");

        await Handler().TryHandleAsync(context, exception, default);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Error);
        entry.EventId.Should().Be(UnhandledEvent);
        entry.Exception.Should().BeSameAs(exception);
        entry.Properties["Method"].Should().Be("POST");
    }

    [Fact]
    public async Task TryHandle_OfACancellationThatIsNotTheClientLeaving_IsAnUnexpectedError()
    {
        var context = HttpHarness.NewContext(_services);

        await Handler().TryHandleAsync(context, new TaskCanceledException("internal timeout"), default);

        context.Response.StatusCode.Should().Be(500);
        _sink.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Error);
    }

    [Theory]
    [InlineData(400, "http.bad_request")]
    [InlineData(408, "http.request_timeout")]
    [InlineData(413, "http.payload_too_large")]
    public async Task TryHandle_OfABadRequest_IsAClientErrorWithItsOwnStatus(int status, string expectedCode)
    {
        var context = HttpHarness.NewContext(_services);

        var handled = await Handler().TryHandleAsync(
            context,
            new BadHttpRequestException("Request body too large: 10485761 bytes.", status),
            default);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(status);
        var body = HttpHarness.BodyOf(context)!.Value;
        body.GetProperty("code").GetString().Should().Be(expectedCode);
        body.ToString().Should().NotContain("10485761");
    }

    [Fact]
    public async Task TryHandle_OfABadRequest_LogsAtInformationWithoutTheException()
    {
        var context = HttpHarness.NewContext(_services);

        await Handler().TryHandleAsync(context, new BadHttpRequestException("bad", 400), default);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogLevel.Information);
        entry.EventId.Should().Be(ClientErrorEvent);
        entry.Exception.Should().BeNull();
        entry.Properties["Status"].Should().Be(400);
    }

    [Fact]
    public async Task TryHandle_LogsTheRoutePatternNeverTheRealPath()
    {
        var context = HttpHarness.NewContext(_services, "GET", "/orders/12345");
        context.Request.QueryString = new QueryString("?token=top-secret");
        context.SetEndpoint(EndpointOf("/orders/{id}"));

        await Handler().TryHandleAsync(context, new InvalidOperationException("boom"), default);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Properties["Route"].Should().Be("/orders/{id}");
        entry.Message.Should().NotContain("12345").And.NotContain("top-secret");
    }

    [Fact]
    public async Task TryHandle_FindsTheRouteOfTheEndpointThatTheExceptionMiddlewareAlreadyCleared()
    {
        var context = HttpHarness.NewContext(_services, "GET", "/orders/12345");
        context.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
        {
            Endpoint = EndpointOf("/orders/{id}"),
            Error = new InvalidOperationException("boom"),
        });

        await Handler().TryHandleAsync(context, new InvalidOperationException("boom"), default);

        _sink.Entries.Should().ContainSingle().Which.Properties["Route"].Should().Be("/orders/{id}");
    }

    [Fact]
    public async Task TryHandle_WithoutARoute_LogsUnmatched()
    {
        var context = HttpHarness.NewContext(_services, "GET", "/wp-login.php");

        await Handler().TryHandleAsync(context, new InvalidOperationException("boom"), default);

        var entry = _sink.Entries.Should().ContainSingle().Which;
        entry.Properties["Route"].Should().Be("unmatched");
        entry.Message.Should().NotContain("wp-login");
    }

    private static RouteEndpoint EndpointOf(string pattern)
        => new(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0, EndpointMetadataCollection.Empty, pattern);

    private GlobalExceptionHandler Handler() => new(new RecordingLogger<GlobalExceptionHandler>(_sink));
}
