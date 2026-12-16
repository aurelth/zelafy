using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetProfessionalProfile;

internal sealed class GetProfessionalProfileHandler(IProfessionalProfileRepository profiles)
    : IQueryHandler<GetProfessionalProfileQuery, ProfessionalProfileView>
{
    public async Task<Result<ProfessionalProfileView>> Handle(GetProfessionalProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await profiles.Find(query.UserId, cancellationToken);

        return profile is null
            ? Result.Failure<ProfessionalProfileView>(MarketplaceErrors.ProfessionalProfileNotFound)
            : ProfessionalProfileViews.Of(profile);
    }
}
