namespace Zelafy.Api.Versioning;

/// <summary>A versão em execução, como a API a expõe (GET /api/version) e a escreve em todo log.</summary>
internal sealed record AppVersionInfo(string Value);

internal static class AppVersion
{
    /// <summary>Variável de ambiente que o deploy preenche com a versão (por exemplo, "sha-&lt;commit&gt;").</summary>
    public const string Variable = "ZELAFY_VERSION";

    /// <summary>Versão de quem roda fora de um deploy (computador do desenvolvedor).</summary>
    public const string Unknown = "dev";

    public static string Resolve(string? fromEnvironment, string? fromAssembly) => throw new NotImplementedException();

    public static AppVersionInfo ResolveFrom(IConfiguration configuration) => throw new NotImplementedException();
}
