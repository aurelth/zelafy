using Microsoft.Extensions.Options;

namespace Zelafy.Persistence;

/// <summary>
/// Configuração inválida derruba a partida, com a razão no log. As mensagens nunca repetem a cadeia de conexão:
/// ela leva a senha e o log não é lugar para ela.
/// </summary>
internal sealed class PostgresOptionsValidator : IValidateOptions<PostgresOptions>
{
    internal static readonly TimeSpan MinimumReadinessTimeout = TimeSpan.FromMilliseconds(100);

    internal static readonly TimeSpan MaximumReadinessTimeout = TimeSpan.FromSeconds(30);

    // Esqueleto do vermelho: aceita qualquer configuração.
    public ValidateOptionsResult Validate(string? name, PostgresOptions options) => ValidateOptionsResult.Success;
}
