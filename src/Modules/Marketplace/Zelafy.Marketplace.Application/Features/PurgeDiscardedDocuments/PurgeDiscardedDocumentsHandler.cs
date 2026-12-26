using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;

internal sealed class PurgeDiscardedDocumentsHandler(
    IDiscardedDocumentRepository discards,
    IFileStorage storage,
    ILogger<PurgeDiscardedDocumentsHandler> logger)
    : ICommandHandler<PurgeDiscardedDocumentsCommand, int>
{
    public async Task<Result<int>> Handle(PurgeDiscardedDocumentsCommand command, CancellationToken cancellationToken)
        => await discards.Purge(
            storage,
            exception => MarketplaceLog.DiscardedDocumentNotDeleted(logger, exception.GetType().Name),
            cancellationToken);
}
