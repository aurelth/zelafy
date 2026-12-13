namespace Zelafy.Api.Http;

internal static class HttpProblemCodes
{
    /// <summary>Código do erro interno inesperado (o 500 do tratador global).</summary>
    public const string Internal = "internal.error";

    public static string For(int statusCode) => throw new NotImplementedException();
}
