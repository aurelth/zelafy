namespace Zelafy.Api.Hosting;

/// <summary>Os nomes das políticas de limite de pedidos; as rotas apontam para eles e <see cref="RateLimitingExtensions"/> os cria.</summary>
internal static class RateLimitPolicies
{
    public const string AuthCode = "auth-code";

    public const string AuthVerify = "auth-verify";

    public const string AuthGeneral = "auth-general";

    public const string DocumentUpload = "document-upload";

    public const string PostalCode = "postal-code";

    public const string OrderSubmit = "order-submit";
}
