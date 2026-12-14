using Npgsql;

namespace Zelafy.Persistence;

/// <summary>
/// Faz as migrations de vários processos que sobem juntos passarem uma de cada vez. O EF Core também trava o banco
/// enquanto migra, mas calcula o que falta aplicar antes de pegar a trava: com duas migrations ou mais, o segundo
/// processo pode achar que ainda falta uma que o primeiro acabou de aplicar. Com esta trava por fora, quem chega
/// depois só começa quando o primeiro termina, e então já não encontra nada a fazer.
/// </summary>
internal interface IMigrationLock
{
    /// <summary>Espera a vez e devolve a trava; ela vale até quem a recebeu descartá-la.</summary>
    Task<IAsyncDisposable> Acquire(CancellationToken cancellationToken);
}

internal sealed class PostgresMigrationLock(NpgsqlDataSource dataSource) : IMigrationLock
{
    // Um número só do Zelafy ("ZELAFY" e 1): a trava é por banco, e nada mais neste banco usa esse número.
    internal const long Key = 0x5A454C41465901;

    public async Task<IAsyncDisposable> Acquire(CancellationToken cancellationToken)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            // A trava de transação some sozinha ao fim dela, até se o processo cair: não sobra trava presa.
            var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(@key)", connection, transaction);
            command.Parameters.Add(new NpgsqlParameter<long>("key", Key));
            await command.ExecuteNonQueryAsync(cancellationToken);

            return new HeldLock(connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class HeldLock(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            // Descartar sem confirmar desfaz a transação, e é isso que solta a trava.
            try
            {
                await transaction.DisposeAsync();
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
