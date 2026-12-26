using Microsoft.EntityFrameworkCore;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>O banco do módulo: o schema <c>identity</c>, com as tabelas em snake_case (o padrão do projeto).</summary>
internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public const string Schema = "identity";

    public DbSet<User> Users => Set<User>();

    public DbSet<LoginChallenge> LoginChallenges => Set<LoginChallenge>();

    public DbSet<UserSession> Sessions => Set<UserSession>();

    public DbSet<DiscardedPhoto> DiscardedPhotos => Set<DiscardedPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
    }
}
