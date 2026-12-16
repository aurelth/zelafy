using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>
/// Como o contexto do módulo é configurado: o mesmo em todo lugar (conexão do escopo, pool para as migrations e o
/// design-time do <c>dotnet ef</c>), para o modelo ser sempre o mesmo.
/// </summary>
internal static class MarketplaceDbOptions
{
    /// <summary>A conexão (e a transação) do escopo: é o que os repositórios usam.</summary>
    public static DbContextOptions<MarketplaceDbContext> For(DbConnection connection)
        => Build(builder => builder.UseNpgsql(connection, ConfigureNpgsql));

    /// <summary>O pool do processo: é o que as migrations usam, fora de qualquer escopo.</summary>
    public static DbContextOptions<MarketplaceDbContext> For(NpgsqlDataSource dataSource)
        => Build(builder => builder.UseNpgsql(dataSource, ConfigureNpgsql));

    /// <summary>Só para o <c>dotnet ef</c> gerar migrations: nenhuma conexão é aberta.</summary>
    public static DbContextOptions<MarketplaceDbContext> ForDesignTime()
        => Build(builder => builder.UseNpgsql("Host=design-time;Database=design-time", ConfigureNpgsql));

    private static DbContextOptions<MarketplaceDbContext> Build(Action<DbContextOptionsBuilder<MarketplaceDbContext>> use)
    {
        var builder = new DbContextOptionsBuilder<MarketplaceDbContext>();
        use(builder);
        builder.UseSnakeCaseNamingConvention();
        return builder.Options;
    }

    // O histórico de migrations fica no schema do módulo: cada módulo migra sozinho.
    private static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder npgsql)
        => npgsql.MigrationsHistoryTable("migrations_history", MarketplaceDbContext.Schema);
}
