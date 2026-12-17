using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.RequestVerificationAdjustment;

internal sealed class RequestVerificationAdjustmentHandler(
    IProfessionalProfileRepository profiles,
    IVerificationNoticeRepository notices,
    TimeProvider time)
    : ICommandHandler<RequestVerificationAdjustmentCommand>
{
    public async Task<Result> Handle(RequestVerificationAdjustmentCommand command, CancellationToken cancellationToken)
    {
        var locked = await profiles.LockForUpdate(command.UserId, cancellationToken);
        if (locked.IsFailure)
        {
            return Result.Failure(MarketplaceErrors.VerificationNotFound);
        }

        var profile = locked.Value;
        var now = time.GetUtcNow();

        var requested = profile.RequestAdjustment(command.ReviewerId, command.Note, now);
        if (requested.IsFailure)
        {
            return requested;
        }

        await profiles.UpdateVerification(profile, cancellationToken);
        await notices.Add(VerificationNotice.Create(profile.UserId, VerificationNoticeKind.NeedsAdjustment, now), cancellationToken);
        return Result.Success();
    }
}
