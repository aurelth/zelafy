using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;

internal sealed class RemoveVerificationDocumentHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    IDiscardedDocumentRepository discards,
    TimeProvider time)
    : ICommandHandler<RemoveVerificationDocumentCommand, VerificationView>
{
    public async Task<Result<VerificationView>> Handle(RemoveVerificationDocumentCommand command, CancellationToken cancellationToken)
    {
        var type = DocumentTypes.Parse(command.Type);
        if (type.IsFailure)
        {
            return Result.Failure<VerificationView>(type.Error);
        }

        var locked = await profiles.LockForDocumentChange(command.UserId, cancellationToken);
        if (locked.IsFailure)
        {
            return Result.Failure<VerificationView>(locked.Error);
        }

        var profile = locked.Value;
        var existing = await documents.Find(command.UserId, type.Value, cancellationToken);
        if (existing is not null)
        {
            await documents.Remove(command.UserId, type.Value, cancellationToken);
            await discards.Add(existing.StorageKey, time.GetUtcNow(), cancellationToken);
        }

        return VerificationViews.Of(profile, await documents.List(command.UserId, cancellationToken));
    }
}
