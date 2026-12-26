using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.ListVerificationQueue;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.GetVerificationCase;

internal sealed class GetVerificationCaseHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    IUserDirectory directory)
    : IQueryHandler<GetVerificationCaseQuery, VerificationCaseView>
{
    public async Task<Result<VerificationCaseView>> Handle(GetVerificationCaseQuery query, CancellationToken cancellationToken)
    {
        var profile = await profiles.Find(query.UserId, cancellationToken);
        if (profile is null || profile.Status == VerificationStatus.Incomplete)
        {
            return Result.Failure<VerificationCaseView>(MarketplaceErrors.VerificationNotFound);
        }

        var people = await directory.Find(
            [.. new[] { profile.UserId, profile.ReviewedBy ?? Guid.Empty }.Where(id => id != Guid.Empty)],
            cancellationToken);
        var sent = await documents.List(query.UserId, cancellationToken);

        var person = people.GetValueOrDefault(profile.UserId);
        var reviewer = profile.ReviewedBy is { } reviewerId ? people.GetValueOrDefault(reviewerId) : null;

        return new VerificationCaseView(
            profile.UserId,
            VerificationViews.CodeOf(profile.Status),
            person?.FullName ?? ListVerificationQueueHandler.UnknownName,
            person?.ShortName ?? ListVerificationQueueHandler.UnknownName,
            person?.MaskedPhone ?? string.Empty,
            profile.Services,
            profile.Cities,
            profile.About,
            profile.ReviewNote,
            profile.SubmittedAt,
            profile.ReviewedAt,
            profile.ReviewedBy is null ? null : reviewer?.ShortName ?? ListVerificationQueueHandler.UnknownName,
            person?.PhotoId,
            [.. sent
                .OrderBy(document => DocumentTypes.All.ToList().IndexOf(document.Type))
                .Select(document => new VerificationCaseDocument(
                    document.Type, document.FileName, document.SizeBytes, document.ContentType, document.UploadedAt))]);
    }
}
