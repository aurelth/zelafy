using Microsoft.EntityFrameworkCore;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.IntegrationTests.Persistence;

internal sealed record Row(Guid Id, string Name);

/// <summary>
/// O que um módulo faz com o <see cref="IDbSession"/>: um contexto do EF Core sobre a conexão do escopo, dentro da
/// transação quando há uma. Dois contextos de módulos diferentes compartilham a mesma conexão e a mesma transação.
/// </summary>
internal abstract class RowContext(DbContextOptions options, string table) : DbContext(options)
{
    public DbSet<Row> Rows => Set<Row>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Row>(row =>
        {
            row.ToTable(table);
            row.HasKey(r => r.Id);
            row.Property(r => r.Id).HasColumnName("id");
            row.Property(r => r.Name).HasColumnName("name");
        });
}

internal sealed class AlphaContext(DbContextOptions<AlphaContext> options) : RowContext(options, "alpha_rows");

internal sealed class BetaContext(DbContextOptions<BetaContext> options) : RowContext(options, "beta_rows");

internal static class SessionContexts
{
    public static async Task<TContext> Open<TContext>(
        this IDbSession session,
        Func<DbContextOptions<TContext>, TContext> create,
        CancellationToken cancellationToken)
        where TContext : DbContext
    {
        var connection = await session.GetOpenConnection(cancellationToken);
        var context = create(new DbContextOptionsBuilder<TContext>().UseNpgsql(connection).Options);

        if (session.Transaction is not null)
        {
            await context.Database.UseTransactionAsync(session.Transaction, cancellationToken);
        }

        return context;
    }

    public static Task<AlphaContext> Alpha(this IDbSession session, CancellationToken cancellationToken)
        => session.Open<AlphaContext>(options => new AlphaContext(options), cancellationToken);

    public static Task<BetaContext> Beta(this IDbSession session, CancellationToken cancellationToken)
        => session.Open<BetaContext>(options => new BetaContext(options), cancellationToken);
}
