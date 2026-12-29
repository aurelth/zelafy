using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>O banco do módulo: o schema <c>marketplace</c>, com as tabelas em snake_case (o padrão do projeto).</summary>
internal sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options) : DbContext(options)
{
    public const string Schema = "marketplace";

    public DbSet<ProfessionalProfile> ProfessionalProfiles => Set<ProfessionalProfile>();

    public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();

    public DbSet<DiscardedDocument> DiscardedDocuments => Set<DiscardedDocument>();

    public DbSet<Notice> Notices => Set<Notice>();

    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();

    public DbSet<CatalogService> CatalogServices => Set<CatalogService>();

    public DbSet<CatalogQuestion> CatalogQuestions => Set<CatalogQuestion>();

    public DbSet<ServedCity> ServedCities => Set<ServedCity>();

    public DbSet<WaitingListEntry> WaitingList => Set<WaitingListEntry>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderPhoto> OrderPhotos => Set<OrderPhoto>();

    public DbSet<Proposal> Proposals => Set<Proposal>();

    public DbSet<Hire> Hires => Set<Hire>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketplaceDbContext).Assembly);
    }
}
