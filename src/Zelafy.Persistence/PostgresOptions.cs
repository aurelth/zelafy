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

    /// <summary>
    /// Se o processo leva o schema dos módulos à versão do código antes de aceitar pedidos. Desligado por padrão:
    /// quem sobe um ambiente liga (<c>Postgres__MigrateOnStart=true</c>) e o ambiente local liga no appsettings.
    /// </summary>
    public bool MigrateOnStart { get; set; }
}
