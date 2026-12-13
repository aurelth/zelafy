using System.Text;

namespace Zelafy.IntegrationTests;

public class ProblemDetailsContractTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task AnUnknownRoute_IsA404Problem()
    {
        var response = await _client.GetAs("/does-not-exist", TestClient.NewId());

        await AssertProblem(response, HttpStatusCode.NotFound, "http.not_found");
    }

    [Fact]
    public async Task AWrongMethod_IsA405Problem()
    {
        var response = await _client.SendAs(HttpMethod.Post, "/api/version", TestClient.NewId());

        await AssertProblem(response, HttpStatusCode.MethodNotAllowed, "http.method_not_allowed");
    }

    [Fact]
    public async Task AMalformedJsonBody_IsA400Problem()
    {
        using var content = new StringContent("{\"name\":", Encoding.UTF8, "application/json");

        var response = await _client.SendAs(HttpMethod.Post, "/test/body", TestClient.NewId(), content);

        await AssertProblem(response, HttpStatusCode.BadRequest, "http.bad_request");
    }

    [Fact]
    public async Task ABodyOfTheWrongType_IsA415Problem()
    {
        using var content = new StringContent("name=x", Encoding.UTF8, "text/plain");

        var response = await _client.SendAs(HttpMethod.Post, "/test/body", TestClient.NewId(), content);

        await AssertProblem(response, HttpStatusCode.UnsupportedMediaType, "http.unsupported_media_type");
    }

    [Theory]
    [InlineData("validation", HttpStatusCode.BadRequest, "test.validation")]
    [InlineData("unauthorized", HttpStatusCode.Unauthorized, "test.unauthorized")]
    [InlineData("forbidden", HttpStatusCode.Forbidden, "test.forbidden")]
    [InlineData("notfound", HttpStatusCode.NotFound, "test.not_found")]
    [InlineData("conflict", HttpStatusCode.Conflict, "test.conflict")]
    [InlineData("failure", HttpStatusCode.InternalServerError, "test.failure")]
    public async Task AFailedResult_BecomesAProblemWithTheCodeOfItsError(string kind, HttpStatusCode status, string code)
    {
        var response = await _client.GetAs($"/test/result/{kind}", TestClient.NewId());

        await AssertProblem(response, status, code);
    }

    [Fact]
    public async Task AFailureResult_NeverShowsItsInternalDescription()
    {
        var response = await _client.GetAs("/test/result/failure", TestClient.NewId());

        (await response.Content.ReadAsStringAsync()).Should().NotContain("detalhe secreto");
    }

    [Fact]
    public async Task AValidationWithDetails_ListsTheMessagesByField()
    {
        var response = await _client.GetAs("/test/result/validation-details", TestClient.NewId());

        var errors = (await response.JsonBody()).GetProperty("errors");
        errors.GetProperty("email").EnumerateArray().Select(message => message.GetString())
            .Should().Equal("Informe o e-mail.", "O e-mail é inválido.");
        errors.GetProperty(string.Empty).EnumerateArray().Select(message => message.GetString())
            .Should().Equal("O pedido está incompleto.");
    }

    [Fact]
    public async Task ASuccessWithoutData_Is204()
    {
        var response = await _client.GetAs("/test/result/ok", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ASuccessWithData_Is200WithTheValue()
    {
        var response = await _client.GetAs("/test/result/value", TestClient.NewId());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.JsonBody()).GetInt32().Should().Be(42);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var body = await response.JsonBody();
        body.GetProperty("status").GetInt32().Should().Be((int)status);
        body.GetProperty("code").GetString().Should().Be(code);
        body.GetProperty("traceId").GetString().Should().MatchRegex("^[0-9a-f]{32}$");
    }
}
