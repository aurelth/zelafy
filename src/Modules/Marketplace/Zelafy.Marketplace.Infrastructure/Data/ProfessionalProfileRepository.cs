using Microsoft.EntityFrameworkCore;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data;

internal sealed class ProfessionalProfileRepository(MarketplaceDb access) : IProfessionalProfileRepository
{
    public async Task<ProfessionalProfile?> Find(Guid userId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        return await db.ProfessionalProfiles.AsNoTracking().SingleOrDefaultAsync(profile => profile.UserId == userId, cancellationToken);
    }

    public async Task<ProfessionalProfile?> FindForUpdate(Guid userId, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);

        // "FOR UPDATE" trava a linha até o fim da transação do comando: quem pedir o mesmo perfil de novo espera, e
        // ao seguir já enxerga o que o primeiro gravou. O SQL é fixo; só o id vai como parâmetro.
        var found = await db.ProfessionalProfiles
            .FromSqlInterpolated($"SELECT * FROM marketplace.professional_profiles WHERE user_id = {userId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return found.SingleOrDefault();
    }

    public async Task Add(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveNew(profile, cancellationToken);
    }

    public async Task Update(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            profile,
            cancellationToken,
            nameof(ProfessionalProfile.Services),
            nameof(ProfessionalProfile.Cities),
            nameof(ProfessionalProfile.About),
            nameof(ProfessionalProfile.UpdatedAt));
    }

    public async Task UpdateVerification(ProfessionalProfile profile, CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        await db.SaveChanged(
            profile,
            cancellationToken,
            nameof(ProfessionalProfile.Status),
            nameof(ProfessionalProfile.ReviewNote),
            nameof(ProfessionalProfile.SubmittedAt),
            nameof(ProfessionalProfile.ReviewedAt),
            nameof(ProfessionalProfile.ReviewedBy));
    }

    public async Task<IReadOnlyList<ProfessionalProfile>> ListByStatus(VerificationStatus status, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        await using var db = await access.Open(cancellationToken);
        var inStatus = db.ProfessionalProfiles.AsNoTracking().Where(profile => profile.Status == status);

        // Quem espera análise: o que espera há mais tempo primeiro. Os decididos: o mais recente primeiro. O id desempata,
        // para a ordem ser sempre a mesma.
        var ordered = status == VerificationStatus.InReview
            ? inStatus.OrderBy(profile => profile.SubmittedAt).ThenBy(profile => profile.UserId)
            : inStatus.OrderByDescending(profile => profile.ReviewedAt).ThenBy(profile => profile.UserId);

        return await ordered.Take(limit).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<VerificationStatus, int>> CountByStatus(CancellationToken cancellationToken)
    {
        await using var db = await access.Open(cancellationToken);
        var counted = await db.ProfessionalProfiles.AsNoTracking()
            .GroupBy(profile => profile.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return counted.ToDictionary(row => row.Status, row => row.Count);
    }
}
