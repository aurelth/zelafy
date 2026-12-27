using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetProfessionalProfile;

internal sealed class GetProfessionalProfileHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    ICatalogRepository catalog)
    : IQueryHandler<GetProfessionalProfileQuery, ProfessionalProfileView>
{
    public async Task<Result<ProfessionalProfileView>> Handle(GetProfessionalProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await profiles.Find(query.UserId, cancellationToken);
        if (profile is null)
        {
            return Result.Failure<ProfessionalProfileView>(MarketplaceErrors.ProfessionalProfileNotFound);
        }

        return ProfessionalProfileViews.Of(
            profile,
            await documents.List(query.UserId, cancellationToken),
            await catalog.LoadProfileOptions(cancellationToken));
    }
}
