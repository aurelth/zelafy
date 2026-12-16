namespace Zelafy.Marketplace.Infrastructure.Data;

internal static class EntityUpdates
{
    /// <summary>
    /// Grava só as colunas que podem mudar na entidade (as demais são imutáveis no domínio). A entidade veio de outro
    /// contexto, por isso é anexada como "sem mudança" e só as colunas informadas são marcadas.
    /// </summary>
    public static async Task SaveChanged<TEntity>(
        this MarketplaceDbContext db,
        TEntity entity,
        CancellationToken cancellationToken,
        params string[] changedProperties)
        where TEntity : class
    {
        var entry = db.Attach(entity);
        foreach (var property in changedProperties)
        {
            entry.Property(property).IsModified = true;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public static async Task SaveNew<TEntity>(this MarketplaceDbContext db, TEntity entity, CancellationToken cancellationToken)
        where TEntity : class
    {
        db.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
    }
}
