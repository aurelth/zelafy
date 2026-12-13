namespace Zelafy.Api.Http;

internal static class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";

    public const string LogProperty = "CorrelationId";

    public static bool IsValid(string? candidate) => throw new NotImplementedException();

    public static string NewId() => throw new NotImplementedException();
}
