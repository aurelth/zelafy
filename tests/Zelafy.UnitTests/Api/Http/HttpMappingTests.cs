using Zelafy.Api.Http;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Api.Http;

public class HttpMappingTests
{
    private static readonly Dictionary<ErrorType, int> ExpectedStatus = new()
    {
        [ErrorType.Validation] = 400,
        [ErrorType.Unauthorized] = 401,
        [ErrorType.Forbidden] = 403,
        [ErrorType.NotFound] = 404,
        [ErrorType.Conflict] = 409,
        [ErrorType.Unavailable] = 503,
        [ErrorType.Failure] = 500,
    };

    public static TheoryData<ErrorType, int> StatusByType
    {
        get
        {
            var data = new TheoryData<ErrorType, int>();
            foreach (var (type, status) in ExpectedStatus)
            {
                data.Add(type, status);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(StatusByType))]
    public void StatusCodeOf_MapsEachErrorTypeToItsStatus(ErrorType type, int expected)
    {
        ErrorHttpMapping.StatusCodeOf(type).Should().Be(expected);
    }

    [Fact]
    public void StatusCodeOf_HasAnExpectationForEveryErrorType()
    {
        // Um ErrorType novo sem status definido cairia em 500 sem ninguém perceber: este teste obriga a decidir.
        ExpectedStatus.Keys.Should().BeEquivalentTo(Enum.GetValues<ErrorType>());
    }

    [Theory]
    [InlineData(400, "http.bad_request")]
    [InlineData(401, "http.unauthorized")]
    [InlineData(403, "http.forbidden")]
    [InlineData(404, "http.not_found")]
    [InlineData(405, "http.method_not_allowed")]
    [InlineData(408, "http.request_timeout")]
    [InlineData(409, "http.conflict")]
    [InlineData(413, "http.payload_too_large")]
    [InlineData(415, "http.unsupported_media_type")]
    [InlineData(429, "http.too_many_requests")]
    [InlineData(418, "http.client_error")]
    [InlineData(499, "http.client_error")]
    [InlineData(500, "http.server_error")]
    [InlineData(503, "http.server_error")]
    public void For_GivesEachStatusAStableCode(int status, string expected)
    {
        HttpProblemCodes.For(status).Should().Be(expected);
    }

    [Fact]
    public void Internal_IsTheCodeOfTheUnexpectedError()
    {
        HttpProblemCodes.Internal.Should().Be("internal.error");
    }

    [Fact]
    public void RateLimited_IsTheCodeOfTheRateLimitRejection_AndIsNotTheGenericOneOf429()
    {
        HttpProblemCodes.RateLimited.Should().Be("http.rate_limited");
        HttpProblemCodes.RateLimited.Should().NotBe(HttpProblemCodes.For(429));
    }
}
