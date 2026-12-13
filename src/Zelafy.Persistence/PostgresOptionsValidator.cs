using Microsoft.Extensions.Options;
using Npgsql;

namespace Zelafy.Persistence;

/// <summary>
/// Configuração inválida derruba a partida, com a razão no log. As mensagens nunca repetem a cadeia de conexão:
/// ela leva a senha e o log não é lugar para ela.
/// </summary>
internal sealed class PostgresOptionsValidator : IValidateOptions<PostgresOptions>
{
    internal static readonly TimeSpan MinimumReadinessTimeout = TimeSpan.FromMilliseconds(100);

    internal static readonly TimeSpan MaximumReadinessTimeout = TimeSpan.FromSeconds(30);

    public ValidateOptionsResult Validate(string? name, PostgresOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];
        failures.AddRange(ConnectionStringFailures(options.ConnectionString));

        if (options.ReadinessTimeout < MinimumReadinessTimeout || options.ReadinessTimeout > MaximumReadinessTimeout)
        {
            failures.Add(
                $"Postgres:ReadinessTimeout deve ficar entre {MinimumReadinessTimeout} e {MaximumReadinessTimeout}.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ConnectionStringFailures(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            yield return "Postgres:ConnectionString não foi informada. Defina a variável de ambiente "
                + "Postgres__ConnectionString ou use dotnet user-secrets.";
            yield break;
        }

        if (!TryParse(connectionString, out var builder))
        {
            // O texto do erro do Npgsql pode citar parte da cadeia: fica de fora de propósito.
            yield return "Postgres:ConnectionString não é uma cadeia de conexão válida.";
            yield break;
        }

        if (string.IsNullOrWhiteSpace(builder.Host))
        {
            yield return "Postgres:ConnectionString precisa informar o Host.";
        }

        if (string.IsNullOrWhiteSpace(builder.Database))
        {
            yield return "Postgres:ConnectionString precisa informar o Database.";
        }
    }

    private static bool TryParse(string connectionString, out NpgsqlConnectionStringBuilder builder)
    {
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString);
            return true;
        }
        catch (ArgumentException)
        {
            builder = new NpgsqlConnectionStringBuilder();
            return false;
        }
    }
}
