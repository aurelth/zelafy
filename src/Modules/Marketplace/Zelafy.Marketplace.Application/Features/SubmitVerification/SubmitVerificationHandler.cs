using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SubmitVerification;

internal sealed class SubmitVerificationHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    TimeProvider time)
    : ICommandHandler<SubmitVerificationCommand, VerificationView>
{
    public async Task<Result<VerificationView>> Handle(SubmitVerificationCommand command, CancellationToken cancellationToken)
    {
        // A trava do perfil faz o envio de um documento que está acontecendo ao mesmo tempo terminar antes desta conferência.
        var locked = await profiles.LockForUpdate(command.UserId, cancellationToken);
        if (locked.IsFailure)
        {
            return Result.Failure<VerificationView>(locked.Error);
        }

        var profile = locked.Value;
        var sent = await documents.List(command.UserId, cancellationToken);

        var submitted = profile.Submit([.. sent.Select(document => document.Type)], time.GetUtcNow());
        if (submitted.IsFailure)
        {
            return Result.Failure<VerificationView>(submitted.Error);
        }

        await profiles.UpdateVerification(profile, cancellationToken);

        return VerificationViews.Of(profile, sent);
    }
}
