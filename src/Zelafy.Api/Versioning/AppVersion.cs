using System.Reflection;
using System.Text.RegularExpressions;

namespace Zelafy.Api.Versioning;

/// <summary>A versão em execução, como a API a expõe (GET /api/version) e a escreve em todo log.</summary>
internal sealed record AppVersionInfo(string Value);

internal static partial class AppVersion
{
    /// <summary>Variável de ambiente que o deploy preenche com a versão (por exemplo, "sha-&lt;commit&gt;").</summary>
    public const string Variable = "ZELAFY_VERSION";

    /// <summary>Versão de quem roda fora de um deploy (computador do desenvolvedor).</summary>
    public const string Unknown = "dev";

    /// <summary>
    /// Escolhe a versão: a da variável de ambiente, se for válida; senão a do assembly (sem o sufixo "+build");
    /// senão "dev". Só caracteres seguros entram, porque o valor vai para um cabeçalho de resposta e para o log.
    /// </summary>
    public static string Resolve(string? fromEnvironment, string? fromAssembly)
    {
        if (IsValid(fromEnvironment))
        {
            return fromEnvironment!;
        }

        var assemblyVersion = fromAssembly?.Split('+')[0];
        return IsValid(assemblyVersion) ? assemblyVersion! : Unknown;
    }

    public static AppVersionInfo ResolveFrom(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var assemblyVersion = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        return new AppVersionInfo(Resolve(configuration[Variable], assemblyVersion));
    }

    private static bool IsValid(string? candidate) => candidate is not null && Safe().IsMatch(candidate);

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,64}$")]
    private static partial Regex Safe();
}
