using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ApproveVerification;

internal sealed class ApproveVerificationHandler(
    IProfessionalProfileRepository profiles,
    IVerificationNoticeRepository notices,
    TimeProvider time)
    : ICommandHandler<ApproveVerificationCommand>
{
    public async Task<Result> Handle(ApproveVerificationCommand command, CancellationToken cancellationToken)
    {
        // A trava do perfil faz dois Admins que decidem ao mesmo tempo passarem um de cada vez: o segundo já encontra o
        // cadastro decidido (409), e só um aviso nasce.
        var locked = await profiles.LockForUpdate(command.UserId, cancellationToken);
        if (locked.IsFailure)
        {
            return Result.Failure(MarketplaceErrors.VerificationNotFound);
        }

        var profile = locked.Value;
        var now = time.GetUtcNow();

        var approved = profile.Approve(command.ReviewerId, now);
        if (approved.IsFailure)
        {
            return approved;
        }

        await profiles.UpdateVerification(profile, cancellationToken);
        await notices.Add(VerificationNotice.Create(profile.UserId, VerificationNoticeKind.Approved, now), cancellationToken);
        return Result.Success();
    }
}
