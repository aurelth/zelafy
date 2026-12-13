using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Zelafy.Api.Http;
using Zelafy.SharedKernel.Results;
using static Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors.BehaviorHelpers;

namespace Zelafy.UnitTests.Api.Http;

public class ResultHttpExtensionsTests
{
    private readonly IServiceProvider _services = HttpHarness.Services();

    public static TheoryData<ErrorType, int, string> ErrorsAndTheirResponses => new()
    {
        { ErrorType.Validation, 400, "thing.invalid" },
        { ErrorType.Unauthorized, 401, "thing.unauthorized" },
        { ErrorType.Forbidden, 403, "thing.forbidden" },
        { ErrorType.NotFound, 404, "thing.not_found" },
        { ErrorType.Conflict, 409, "thing.conflict" },
        { ErrorType.Failure, 500, "thing.failed" },
    };

    [Fact]
    public async Task ToHttpResult_OfASuccessWithoutData_Is204WithNoBody()
    {
        var context = await ExecuteAsync(Result.Success().ToHttpResult());

        context.Response.StatusCode.Should().Be(204);
        HttpHarness.BodyOf(context).Should().BeNull();
    }

    [Fact]
    public async Task ToHttpResult_OfASuccessWithData_Is200WithTheValue()
    {
        var context = await ExecuteAsync(Result.Success(42).ToHttpResult());

        context.Response.StatusCode.Should().Be(200);
        HttpHarness.BodyOf(context)!.Value.GetInt32().Should().Be(42);
    }

    [Fact]
    public async Task ToHttpResult_OfASuccessWithData_UsesTheGivenFactory()
    {
        var context = await ExecuteAsync(Result.Success(7).ToHttpResult(value => Results.Created($"/things/{value}", value)));

        context.Response.StatusCode.Should().Be(201);
        context.Response.Headers.Location.ToString().Should().Be("/things/7");
    }

    [Fact]
    public async Task ToHttpResult_OfAFailure_DoesNotCallTheSuccessFactory()
    {
        var called = false;
        IResult Factory(int value)
        {
            called = true;
            return Results.Ok(value);
        }

        var context = await ExecuteAsync(Result.Failure<int>(ErrorOf(ErrorType.NotFound)).ToHttpResult(Factory));

        called.Should().BeFalse();
        context.Response.StatusCode.Should().Be(404);
    }

    [Theory]
    [MemberData(nameof(ErrorsAndTheirResponses))]
    public async Task ToHttpResult_OfAFailure_IsAProblemWithTheStatusAndTheCodeOfTheError(
        ErrorType type,
        int expectedStatus,
        string expectedCode)
    {
        var context = await ExecuteAsync(Result.Failure(ErrorOf(type)).ToHttpResult());

        context.Response.StatusCode.Should().Be(expectedStatus);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        var body = HttpHarness.BodyOf(context)!.Value;
        body.GetProperty("status").GetInt32().Should().Be(expectedStatus);
        body.GetProperty("code").GetString().Should().Be(expectedCode);
    }

    [Fact]
    public async Task ToHttpResult_OfAFailureWithData_IsTheSameProblem()
    {
        var context = await ExecuteAsync(Result.Failure<int>(ErrorOf(ErrorType.Conflict)).ToHttpResult());

        context.Response.StatusCode.Should().Be(409);
        HttpHarness.BodyOf(context)!.Value.GetProperty("code").GetString().Should().Be("thing.conflict");
    }

    [Fact]
    public async Task ToHttpResult_OfAFailure_CarriesTheTraceId()
    {
        using var activity = new Activity("probe").Start();

        var context = await ExecuteAsync(Result.Failure(ErrorOf(ErrorType.NotFound)).ToHttpResult());

        HttpHarness.BodyOf(context)!.Value.GetProperty("traceId").GetString().Should().Be(activity.TraceId.ToString());
    }

    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Unauthorized)]
    [InlineData(ErrorType.Forbidden)]
    public async Task ToHttpResult_OfAnExpectedFailure_ShowsTheDescriptionToTheClient(ErrorType type)
    {
        var error = ErrorOf(type);

        var context = await ExecuteAsync(Result.Failure(error).ToHttpResult());

        HttpHarness.BodyOf(context)!.Value.GetProperty("detail").GetString().Should().Be(error.Description);
    }

    [Fact]
    public async Task ToHttpResult_OfAnUnexpectedFailure_HidesTheInternalDescription()
    {
        var error = Error.Failure("payments.gateway_down", "Connection to db-7 timed out after 30s");

        var context = await ExecuteAsync(Result.Failure(error).ToHttpResult());

        var body = HttpHarness.BodyOf(context)!.Value;
        body.GetProperty("code").GetString().Should().Be("payments.gateway_down");
        body.GetProperty("detail").GetString().Should().NotContain("db-7");
    }

    [Fact]
    public async Task ToHttpResult_OfAValidationWithDetails_GroupsTheMessagesByField()
    {
        var error = Error.Validation(
            "register.invalid",
            "Dados inválidos.",
            [
                new ErrorDetail("email", "email.required", "Informe o e-mail."),
                new ErrorDetail("email", "email.invalid", "O e-mail é inválido."),
                new ErrorDetail("name", "name.required", "Informe o nome."),
                new ErrorDetail(string.Empty, "request.incomplete", "O pedido está incompleto."),
            ]);

        var context = await ExecuteAsync(Result.Failure(error).ToHttpResult());

        var errors = HttpHarness.BodyOf(context)!.Value.GetProperty("errors");
        errors.GetProperty("email").EnumerateArray().Select(message => message.GetString())
            .Should().Equal("Informe o e-mail.", "O e-mail é inválido.");
        errors.GetProperty("name").EnumerateArray().Select(message => message.GetString())
            .Should().Equal("Informe o nome.");
        errors.GetProperty(string.Empty).EnumerateArray().Select(message => message.GetString())
            .Should().Equal("O pedido está incompleto.");
    }

    [Fact]
    public async Task ToHttpResult_OfAValidationWithoutDetails_HasNoErrorsProperty()
    {
        var context = await ExecuteAsync(Result.Failure(ErrorOf(ErrorType.Validation)).ToHttpResult());

        HttpHarness.BodyOf(context)!.Value.TryGetProperty("errors", out _).Should().BeFalse();
    }

    [Fact]
    public void ToHttpResult_RejectsANullResult()
    {
        var withoutData = () => ((Result)null!).ToHttpResult();
        var withData = () => ((Result<int>)null!).ToHttpResult();

        withoutData.Should().Throw<ArgumentNullException>();
        withData.Should().Throw<ArgumentNullException>();
    }

    private async Task<DefaultHttpContext> ExecuteAsync(IResult result)
    {
        var context = HttpHarness.NewContext(_services);
        await result.ExecuteAsync(context);
        return context;
    }
}
