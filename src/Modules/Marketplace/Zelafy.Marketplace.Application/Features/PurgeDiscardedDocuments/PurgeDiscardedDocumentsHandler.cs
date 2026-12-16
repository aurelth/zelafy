using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;

internal sealed class PurgeDiscardedDocumentsHandler(
    IDiscardedDocumentRepository discards,
    IDocumentStorage storage,
    ILogger<PurgeDiscardedDocumentsHandler> logger)
    : ICommandHandler<PurgeDiscardedDocumentsCommand, int>
{
    /// <summary>Quantos arquivos uma chamada apaga: o que passar disso fica para a próxima.</summary>
    internal const int BatchSize = 50;

    public async Task<Result<int>> Handle(PurgeDiscardedDocumentsCommand command, CancellationToken cancellationToken)
    {
        var purged = 0;

        foreach (var key in await discards.ListPending(BatchSize, cancellationToken))
        {
            try
            {
                await storage.Delete(key, cancellationToken);
            }
#pragma warning disable CA1031 // Um arquivo que não saiu não pode impedir os outros: ele continua na lista para a próxima limpeza.
            catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
            {
                MarketplaceLog.DiscardedDocumentNotDeleted(logger, exception.GetType().Name);
                continue;
            }

            await discards.Complete(key, cancellationToken);
            purged++;
        }

        return purged;
    }
}
