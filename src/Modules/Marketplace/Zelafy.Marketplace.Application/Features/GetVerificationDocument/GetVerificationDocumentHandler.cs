using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.GetVerificationDocument;

internal sealed class GetVerificationDocumentHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    IFileStorage storage,
    ILogger<GetVerificationDocumentHandler> logger)
    : IQueryHandler<GetVerificationDocumentQuery, VerificationDocumentContent>
{
    public async Task<Result<VerificationDocumentContent>> Handle(GetVerificationDocumentQuery query, CancellationToken cancellationToken)
    {
        var type = DocumentTypes.Parse(query.Type);
        if (type.IsFailure)
        {
            return Result.Failure<VerificationDocumentContent>(type.Error);
        }

        var profile = await profiles.Find(query.UserId, cancellationToken);
        if (profile is null || profile.Status == VerificationStatus.Incomplete)
        {
            return Result.Failure<VerificationDocumentContent>(MarketplaceErrors.VerificationNotFound);
        }

        var document = await documents.Find(query.UserId, type.Value, cancellationToken);
        if (document is null)
        {
            return Result.Failure<VerificationDocumentContent>(MarketplaceErrors.DocumentUnavailable);
        }

        var content = await storage.Open(document.StorageKey, cancellationToken);
        if (content is null)
        {
            // A linha existe e o arquivo não: no desenvolvimento a memória se perde a cada partida; em produção é um problema.
            MarketplaceLog.DocumentFileMissing(logger, type.Value);
            return Result.Failure<VerificationDocumentContent>(MarketplaceErrors.DocumentUnavailable);
        }

        MarketplaceLog.DocumentOpenedByReviewer(logger, type.Value);
        return new VerificationDocumentContent(content, document.ContentType);
    }
}
