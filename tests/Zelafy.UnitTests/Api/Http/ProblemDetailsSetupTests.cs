using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Zelafy.UnitTests.Api.Http;

public class ProblemDetailsSetupTests
{
    private readonly ServiceProvider _services = HttpHarness.Services();

    [Fact]
    public async Task Write_AddsTheTraceIdOfTheRequestWhenThereIsNoActivity()
    {
        var context = HttpHarness.NewContext(_services);
        context.TraceIdentifier = "trace-123";

        await WriteAsync(context, new ProblemDetails { Status = 404 });

        HttpHarness.BodyOf(context)!.Value.GetProperty("traceId").GetString().Should().Be("trace-123");
    }

    [Fact]
    public async Task Write_UsesTheTraceIdOfTheCurrentActivity()
    {
        var context = HttpHarness.NewContext(_services);
        using var activity = new Activity("probe").Start();

        await WriteAsync(context, new ProblemDetails { Status = 404 });

        HttpHarness.BodyOf(context)!.Value.GetProperty("traceId").GetString()
            .Should().Be(activity.TraceId.ToString())
            .And.MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task Write_AddsTheCodeOfTheStatusWhenThereIsNone()
    {
        var context = HttpHarness.NewContext(_services);

        await WriteAsync(context, new ProblemDetails { Status = 404 });

        HttpHarness.BodyOf(context)!.Value.GetProperty("code").GetString().Should().Be("http.not_found");
    }

    [Fact]
    public async Task Write_KeepsTheCodeOfABusinessError()
    {
        var context = HttpHarness.NewContext(_services);
        var problem = new ProblemDetails { Status = 409 };
        problem.Extensions["code"] = "orders.already_paid";

        await WriteAsync(context, problem);

        HttpHarness.BodyOf(context)!.Value.GetProperty("code").GetString().Should().Be("orders.already_paid");
    }

    [Fact]
    public async Task Write_UsesTheStatusOfTheResponseWhenTheProblemHasNone()
    {
        var context = HttpHarness.NewContext(_services);
        context.Response.StatusCode = 405;

        await WriteAsync(context, new ProblemDetails());

        HttpHarness.BodyOf(context)!.Value.GetProperty("code").GetString().Should().Be("http.method_not_allowed");
    }

    private Task WriteAsync(HttpContext context, ProblemDetails problem)
        => _services.GetRequiredService<IProblemDetailsService>()
            .TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem })
            .AsTask();
}
