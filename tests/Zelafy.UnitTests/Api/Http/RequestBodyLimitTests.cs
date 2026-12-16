using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Zelafy.Api.Http;

namespace Zelafy.UnitTests.Api.Http;

public class RequestBodyLimitTests
{
    private const long Limit = 1000;

    private sealed class FakeBodySizeFeature(bool readOnly = false) : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; } = readOnly;

        public long? MaxRequestBodySize { get; set; } = 30_000_000;
    }

    private sealed record Run(DefaultHttpContext Context, FakeBodySizeFeature Feature, bool NextWasCalled);

    private static async Task<Run> Apply(long? limit, long? contentLength = null, bool readOnlyFeature = false)
    {
        var context = HttpHarness.NewContext(HttpHarness.Services(), "PUT");
        context.Request.ContentLength = contentLength;
        var feature = new FakeBodySizeFeature(readOnlyFeature);
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);

        if (limit is { } max)
        {
            context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new RequestBodyLimitMetadata(max)), "com limite"));
        }

        var nextWasCalled = false;
        await RequestBodyLimit.Apply(context, _ =>
        {
            nextWasCalled = true;
            return Task.CompletedTask;
        });

        return new Run(context, feature, nextWasCalled);
    }

    [Fact]
    public async Task ARouteWithoutALimit_IsLeftAlone()
    {
        var run = await Apply(limit: null, contentLength: 50_000_000);

        run.NextWasCalled.Should().BeTrue();
        run.Feature.MaxRequestBodySize.Should().Be(30_000_000);
        run.Context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task ABodyThatSaysItIsOverTheLimit_IsTurnedAwayWith413_WithoutReachingTheRoute()
    {
        var run = await Apply(Limit, contentLength: Limit + 1);

        run.NextWasCalled.Should().BeFalse();
        run.Context.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        HttpHarness.BodyOf(run.Context)!.Value.GetProperty("code").GetString().Should().Be("http.payload_too_large");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(Limit)]
    public async Task ABodyWithinTheLimitOrOfUnknownSize_Passes_AndTheServerIsToldWhereToCutTheReading(long? contentLength)
    {
        var run = await Apply(Limit, contentLength);

        run.NextWasCalled.Should().BeTrue();
        run.Feature.MaxRequestBodySize.Should().Be(Limit);
    }

    [Fact]
    public async Task WhenTheServerDoesNotLetTheLimitChange_TheRequestStillPasses()
    {
        var run = await Apply(Limit, contentLength: 10, readOnlyFeature: true);

        run.NextWasCalled.Should().BeTrue();
        run.Feature.MaxRequestBodySize.Should().Be(30_000_000);
    }

    [Fact]
    public void TheLimitOfARoute_MustBePositive()
    {
        var builder = new FakeConventionBuilder();

        var zero = () => builder.LimitRequestBody(0);

        zero.Should().Throw<ArgumentOutOfRangeException>();
        builder.LimitRequestBody(5).Should().BeSameAs(builder);
        builder.Added.Should().ContainSingle().Which.Should().Be(new RequestBodyLimitMetadata(5));
    }

    private sealed class FakeConventionBuilder : Microsoft.AspNetCore.Builder.IEndpointConventionBuilder
    {
        public List<object> Added { get; } = [];

        public void Add(Action<Microsoft.AspNetCore.Builder.EndpointBuilder> convention)
        {
            var endpoint = new FakeEndpointBuilder();
            convention(endpoint);
            Added.AddRange(endpoint.Metadata);
        }

        private sealed class FakeEndpointBuilder : Microsoft.AspNetCore.Builder.EndpointBuilder
        {
            public override Endpoint Build() => throw new NotSupportedException();
        }
    }
}
