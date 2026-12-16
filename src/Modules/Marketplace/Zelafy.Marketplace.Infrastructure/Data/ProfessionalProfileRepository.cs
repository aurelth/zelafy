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
}
