using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>O banco do módulo: o schema <c>marketplace</c>, com as tabelas em snake_case (o padrão do projeto).</summary>
internal sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options)
{
    public const string Schema = "marketplace";

    public DbSet<ProfessionalProfile> ProfessionalProfiles => Set<ProfessionalProfile>();

    public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();

    public DbSet<DiscardedDocument> DiscardedDocuments => Set<DiscardedDocument>();

    public DbSet<VerificationNotice> VerificationNotices => Set<VerificationNotice>();

    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();

    public DbSet<CatalogService> CatalogServices => Set<CatalogService>();

    public DbSet<CatalogQuestion> CatalogQuestions => Set<CatalogQuestion>();

    public DbSet<ServedCity> ServedCities => Set<ServedCity>();

    public DbSet<WaitingListEntry> WaitingList => Set<WaitingListEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketplaceDbContext).Assembly);
    }
}
