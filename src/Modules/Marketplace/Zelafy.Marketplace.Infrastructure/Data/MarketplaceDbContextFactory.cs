using Microsoft.EntityFrameworkCore.Design;

namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>Só o <c>dotnet ef migrations add</c> usa: dá a ele o contexto sem precisar subir a API nem o banco.</summary>
internal sealed class MarketplaceDbContextFactory : IDesignTimeDbContextFactory<MarketplaceDbContext>
{
    public MarketplaceDbContext CreateDbContext(string[] args) => new(MarketplaceDbOptions.ForDesignTime());
}
