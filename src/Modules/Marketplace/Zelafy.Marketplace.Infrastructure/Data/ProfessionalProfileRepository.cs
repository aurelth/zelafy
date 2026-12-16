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
            nameof(ProfessionalProfile.ReviewedAt));
    }
}
