using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Http;

internal static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result) => throw new NotImplementedException();

    public static IResult ToHttpResult<T>(this Result<T> result, Func<T, IResult>? onSuccess = null)
        => throw new NotImplementedException();
}
