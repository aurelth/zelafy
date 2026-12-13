namespace Zelafy.Persistence;

/// <summary>
/// A configuração do PostgreSQL, na seção "Postgres". A cadeia de conexão leva senha: ela vem só de variável de
/// ambiente (<c>Postgres__ConnectionString</c>) ou de user-secrets, nunca de um arquivo versionado.
/// </summary>
public sealed class PostgresOptions
{
    public const string SectionName = "Postgres";

    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Quanto a checagem de prontidão espera o banco responder antes de dizer que ele não está pronto.</summary>
    public TimeSpan ReadinessTimeout { get; set; } = TimeSpan.FromSeconds(3);
}
