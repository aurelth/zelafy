using System.Text.RegularExpressions;

namespace Zelafy.Api.Http;

/// <summary>
/// Identificador que liga todas as linhas de log de uma requisição (e o que o cliente recebe de volta).
/// Um valor enviado pelo cliente só é aceito se for seguro: um valor livre permitiria forjar linhas de log.
/// </summary>
internal static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";

    public const string LogProperty = "CorrelationId";

    public static bool IsValid(string? candidate) => candidate is not null && Safe().IsMatch(candidate);

    /// <summary>Um identificador novo: 32 caracteres hexadecimais (um uuid v7 sem hifens).</summary>
    public static string NewId() => Guid.CreateVersion7().ToString("N");

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,64}$")]
    private static partial Regex Safe();
}
