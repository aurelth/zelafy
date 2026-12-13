using System.Data.Common;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// Os poucos comandos SQL dos testes, sempre pela conexão e pela transação da sessão, como um repositório faria.
/// As tabelas ficam em <see cref="PersistenceDatabase"/>.
/// </summary>
internal static class SessionSql
{
    public static Task InsertItem(this IDbSession session, Guid id, string name)
        => session.Run(
            "INSERT INTO items (id, name) VALUES (@id, @name)",
            new NpgsqlParameter("id", id),
            new NpgsqlParameter("name", name));

    public static Task InsertTag(this IDbSession session, Guid id, string value)
        => session.Run(
            "INSERT INTO tags (id, value) VALUES (@id, @value)",
            new NpgsqlParameter("id", id),
            new NpgsqlParameter("value", value));

    public static async Task<long> CountItems(this IDbSession session, Guid id)
        => (long)(await session.Query("SELECT count(*) FROM items WHERE id = @id", new NpgsqlParameter("id", id)))!;

    public static async Task<int> BackendPid(this IDbSession session)
        => (int)(await session.Query("SELECT pg_backend_pid()"))!;

    private static async Task Run(this IDbSession session, string sql, params NpgsqlParameter[] parameters)
    {
        await using var command = await session.Command(sql, parameters);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> Query(this IDbSession session, string sql, params NpgsqlParameter[] parameters)
    {
        await using var command = await session.Command(sql, parameters);
        return await command.ExecuteScalarAsync();
    }

    private static async Task<DbCommand> Command(this IDbSession session, string sql, NpgsqlParameter[] parameters)
    {
        var connection = await session.GetOpenConnection(CancellationToken.None);
        var command = connection.CreateCommand();
        command.Transaction = session.Transaction;
        command.CommandText = sql;
        command.Parameters.AddRange(parameters);
        return command;
    }
}
