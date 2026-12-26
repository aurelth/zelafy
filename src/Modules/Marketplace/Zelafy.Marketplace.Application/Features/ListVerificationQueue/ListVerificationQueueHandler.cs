using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ListVerificationQueue;

internal sealed class ListVerificationQueueHandler(IProfessionalProfileRepository profiles, IUserDirectory directory)
    : IQueryHandler<ListVerificationQueueQuery, VerificationQueueView>
{
    /// <summary>O mais que a lista mostra de uma vez. Passou disso, o Admin decide os primeiros e a lista anda.</summary>
    internal const int MaxItems = 100;

    /// <summary>O que a lista mostra de quem não tem nome (não deveria acontecer: quem atende já concluiu o cadastro).</summary>
    internal const string UnknownName = "Sem nome";

    public async Task<Result<VerificationQueueView>> Handle(ListVerificationQueueQuery query, CancellationToken cancellationToken)
    {
        var status = VerificationViews.ParseReviewStatus(query.Status);
        if (status.IsFailure)
        {
            return Result.Failure<VerificationQueueView>(status.Error);
        }

        var counts = await profiles.CountByStatus(cancellationToken);
        var listed = await profiles.ListByStatus(status.Value, MaxItems, cancellationToken);
        var cards = await directory.Find([.. listed.Select(profile => profile.UserId)], cancellationToken);

        return new VerificationQueueView(
            new VerificationCountsView(
                counts.GetValueOrDefault(VerificationStatus.InReview),
                counts.GetValueOrDefault(VerificationStatus.Approved),
                counts.GetValueOrDefault(VerificationStatus.NeedsAdjustment)),
            [.. listed.Select(profile => new VerificationQueueItem(
                profile.UserId,
                cards.GetValueOrDefault(profile.UserId)?.ShortName ?? UnknownName,
                profile.Services,
                profile.Cities,
                profile.SubmittedAt,
                profile.ReviewedAt,
                cards.GetValueOrDefault(profile.UserId)?.PhotoId))]);
    }
}
