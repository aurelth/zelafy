using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>Leva o schema <c>identity</c> à versão do código. Quem decide se roda na partida é a persistência.</summary>
internal sealed class IdentityMigrator(NpgsqlDataSource dataSource) : IModuleMigrator
{
    public string Module => "Identity";

    public async Task Migrate(CancellationToken cancellationToken)
    {
        await using var db = new IdentityDbContext(IdentityDbOptions.For(dataSource));
        await db.Database.MigrateAsync(cancellationToken);
    }
}
