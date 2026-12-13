using System.Data;
using System.Data.Common;
using Microsoft.Extensions.Logging;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

/// <summary>
/// Uma conexão e uma transação PostgreSQL por escopo, compartilhadas por todos os módulos. Um escopo é uma
/// requisição ou um job e usa a instância em sequência, nunca em paralelo. A conexão sai do pool na primeira
/// necessidade e volta ao pool quando o escopo termina; a transação só existe entre <see cref="Begin"/> e
/// <see cref="Commit"/> ou <see cref="Rollback"/>.
/// </summary>
internal sealed class AtomicWork(NpgsqlDataSource dataSource, ILogger<AtomicWork> logger)
    : IAtomicWork, IDbSession, IAsyncDisposable, IDisposable
{
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;

    public DbTransaction? Transaction => _transaction;

    public async ValueTask<DbConnection> GetOpenConnection(CancellationToken cancellationToken)
        => await OpenConnection(cancellationToken);

    public async Task Begin(CancellationToken cancellationToken)
    {
        if (_transaction is not null)
        {
            throw new InvalidOperationException(
                "Já existe uma transação aberta neste escopo. Um comando não despacha outro comando dentro da própria transação.");
        }

        var connection = await OpenConnection(cancellationToken);
        _transaction = await connection.BeginTransactionAsync(cancellationToken);
    }

    public async Task Commit(CancellationToken cancellationToken)
    {
        var transaction = _transaction
            ?? throw new InvalidOperationException("Não há transação aberta para confirmar.");

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            // Dando certo ou não, a transação acabou: o PostgreSQL já a desfez se o commit falhou, e o Rollback
            // que o pipeline chama depois não encontra mais nada para desfazer.
            await EndTransaction(transaction);
        }
    }

    public async Task Rollback(CancellationToken cancellationToken)
    {
        var transaction = _transaction;
        if (transaction is null)
        {
            return;
        }

        var failed = false;
        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
#pragma warning disable CA1031 // Caminho de erro: o desfazer nunca pode esconder a falha que o motivou.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            failed = true;
            PersistenceLog.RollbackFailed(logger, exception);
        }
        finally
        {
            await EndTransaction(transaction);
        }

        if (failed)
        {
            // Uma conexão que não conseguiu desfazer não volta ao pool com a transação em estado desconhecido.
            await DiscardConnection();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            PersistenceLog.TransactionLeftOpen(logger);
            await Rollback(CancellationToken.None);
        }

        await DiscardConnection();
    }

    public void Dispose()
    {
        if (_transaction is not null)
        {
            PersistenceLog.TransactionLeftOpen(logger);
            _transaction.Dispose();
            _transaction = null;
        }

        _connection?.Dispose();
        _connection = null;
    }

    private async ValueTask<NpgsqlConnection> OpenConnection(CancellationToken cancellationToken)
    {
        if (_connection is { State: ConnectionState.Open })
        {
            return _connection;
        }

        if (_transaction is not null)
        {
            throw new InvalidOperationException("A conexão da transação aberta foi perdida; desfaça a transação.");
        }

        // Sem transação, uma conexão que caiu é trocada por outra: o escopo continua utilizável.
        await DiscardConnection();
        _connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return _connection;
    }

    private async ValueTask EndTransaction(NpgsqlTransaction transaction)
    {
        _transaction = null;
        await transaction.DisposeAsync();
    }

    private async ValueTask DiscardConnection()
    {
        var connection = _connection;
        _connection = null;

        if (connection is not null)
        {
            await connection.DisposeAsync();
        }
    }
}
