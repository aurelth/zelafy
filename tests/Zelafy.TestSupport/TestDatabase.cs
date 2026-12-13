using Npgsql;

namespace Zelafy.TestSupport;

/// <summary>
/// Um banco novo, só de quem o pediu (em geral uma classe de testes), criado no <see cref="PostgresServer"/> e
/// apagado no fim. Bancos separados deixam as classes de testes rodarem em paralelo sem se enxergar.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _administratorConnectionString;
    private readonly string _name;

    private TestDatabase(string administratorConnectionString, string name, string connectionString)
    {
        _administratorConnectionString = administratorConnectionString;
        _name = name;
        ConnectionString = connectionString;
    }

    /// <summary>A cadeia de conexão do banco criado.</summary>
    public string ConnectionString { get; }

    /// <summary>A senha da cadeia de conexão. Os testes a procuram nos logs e nas respostas: ela nunca pode aparecer.</summary>
    public string Password => new NpgsqlConnectionStringBuilder(ConnectionString).Password ?? string.Empty;

    public static async Task<TestDatabase> Create()
    {
        var administrator = await PostgresServer.AdministratorConnectionString();

        // O nome é gerado aqui (letras minúsculas e números): não há entrada de fora na instrução.
        var name = $"zelafy_test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(administrator))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE {name}";
            await command.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(administrator) { Database = name };
        return new TestDatabase(administrator, name, builder.ConnectionString);
    }

    /// <summary>Abre uma conexão nova, que o teste fecha.</summary>
    public async Task<NpgsqlConnection> Open()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public async Task Execute(string sql)
    {
        await using var connection = await Open();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T?> Scalar<T>(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = await Open();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        var value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? default : (T)value;
    }

    public async ValueTask DisposeAsync()
    {
        // As conexões do pool estático deste banco morrem antes de ele ser apagado; o FORCE derruba as que sobrarem.
        using (var pooled = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(pooled);
        }

        await using var connection = new NpgsqlConnection(_administratorConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS {_name} WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }
}
