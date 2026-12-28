using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class CatalogRepository(MarketplaceDb access) : ICatalogRepository
{
    // O número é só o nome da trava dentro do banco: qualquer um serve, desde que ninguém mais use o mesmo.
    private const long CatalogLockKey = 7_301_202_612;

    public async Task Lock(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({CatalogLockKey})", cancellationToken);
    }

    public async Task<ServiceCatalog> LoadServices(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return new ServiceCatalog(
            await db.ServiceCategories.AsNoTracking().ToListAsync(cancellationToken),
            await db.CatalogServices.AsNoTracking().ToListAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<CatalogQuestion>> LoadQuestions(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.CatalogQuestions.AsNoTracking()
            .OrderBy(question => question.Position)
            .ThenBy(question => question.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ServedCity>> LoadCities(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.ServedCities.AsNoTracking()
            .OrderBy(city => city.Position)
            .ThenBy(city => city.Code)
            .ToListAsync(cancellationToken);
    }

    public async Task<CatalogUsage> CountUsage(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // Quem faz três serviços da mesma categoria conta uma vez só nela.
        var categories = await db.Database.SqlQuery<UsageRow>($"""
            SELECT s.category_code AS code, count(DISTINCT p.user_id)::int AS total
            FROM marketplace.professional_profiles p
            JOIN marketplace.catalog_services s ON s.code = ANY (p.services)
            GROUP BY s.category_code
            """).ToDictionaryAsync(row => row.Code, row => row.Total, cancellationToken);

        var cities = await db.Database.SqlQuery<UsageRow>($"""
            SELECT c.code AS code, count(*)::int AS total
            FROM marketplace.professional_profiles p
            JOIN marketplace.served_cities c ON c.code = ANY (p.cities)
            GROUP BY c.code
            """).ToDictionaryAsync(row => row.Code, row => row.Total, cancellationToken);

        var waiting = await db.WaitingList
            .GroupBy(entry => entry.IbgeCode)
            .Select(city => new { city.Key, Total = city.Count() })
            .ToDictionaryAsync(city => city.Key, city => city.Total, cancellationToken);

        return new CatalogUsage(categories, cities, waiting);
    }

    public async Task Save(ServiceCatalog catalog, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        await using var db = await access.Open(cancellationToken);
        db.AddRange(catalog.NewItems);
        db.UpdateRange(catalog.ChangedItems.Except(catalog.NewItems));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceQuestions(string? serviceCode, IReadOnlyList<CatalogQuestion> questions, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.CatalogQuestions.Where(question => question.ServiceCode == serviceCode).ExecuteDeleteAsync(cancellationToken);
        db.AddRange(questions);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddCity(ServedCity city, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(city, cancellationToken);
    }

    public async Task UpdateCity(ServedCity city, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(city, cancellationToken, nameof(ServedCity.IsActive));
    }

    private sealed record UsageRow(string Code, int Total);
}
