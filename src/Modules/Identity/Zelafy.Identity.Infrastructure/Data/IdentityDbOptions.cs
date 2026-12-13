using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>
/// Como o contexto do módulo é configurado: o mesmo em todo lugar (conexão do escopo, pool para as migrations e o
/// design-time do <c>dotnet ef</c>), para o modelo ser sempre o mesmo.
/// </summary>
internal static class IdentityDbOptions
{
    /// <summary>A conexão (e a transação) do escopo: é o que os repositórios usam.</summary>
    public static DbContextOptions<IdentityDbContext> For(DbConnection connection)
        => Build(builder => builder.UseNpgsql(connection, ConfigureNpgsql));

    /// <summary>O pool do processo: é o que as migrations usam, fora de qualquer escopo.</summary>
    public static DbContextOptions<IdentityDbContext> For(NpgsqlDataSource dataSource)
        => Build(builder => builder.UseNpgsql(dataSource, ConfigureNpgsql));

    /// <summary>Só para o <c>dotnet ef</c> gerar migrations: nenhuma conexão é aberta.</summary>
    public static DbContextOptions<IdentityDbContext> ForDesignTime()
        => Build(builder => builder.UseNpgsql("Host=design-time;Database=design-time", ConfigureNpgsql));

    private static DbContextOptions<IdentityDbContext> Build(Action<DbContextOptionsBuilder<IdentityDbContext>> use)
    {
        var builder = new DbContextOptionsBuilder<IdentityDbContext>();
        use(builder);
        builder.UseSnakeCaseNamingConvention();
        return builder.Options;
    }

    // O histórico de migrations fica no schema do módulo: cada módulo migra sozinho.
    private static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder npgsql)
        => npgsql.MigrationsHistoryTable("migrations_history", IdentityDbContext.Schema);
}
