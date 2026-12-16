using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>Leva o schema <c>marketplace</c> à versão do código. Quem decide se roda na partida é a persistência.</summary>
internal sealed class MarketplaceMigrator(NpgsqlDataSource dataSource) : IModuleMigrator
{
    public string Module => "Marketplace";

    public async Task Migrate(CancellationToken cancellationToken)
    {
        await using var db = new MarketplaceDbContext(MarketplaceDbOptions.For(dataSource));
        await db.Database.MigrateAsync(cancellationToken);
    }
}
