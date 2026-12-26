using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.UploadVerificationDocument;

internal sealed class UploadVerificationDocumentHandler(
    IProfessionalProfileRepository profiles,
    IVerificationDocumentRepository documents,
    IDiscardedDocumentRepository discards,
    IFileStorage storage,
    TimeProvider time,
    ILogger<UploadVerificationDocumentHandler> logger)
    : ICommandHandler<UploadVerificationDocumentCommand, VerificationView>
{
    public async Task<Result<VerificationView>> Handle(UploadVerificationDocumentCommand command, CancellationToken cancellationToken)
    {
        // O validador já recusou o tipo inválido; o domínio confere de novo para o handler não depender de quem o chama.
        var type = DocumentTypes.Parse(command.Type);
        if (type.IsFailure)
        {
            return Result.Failure<VerificationView>(type.Error);
        }

        // O arquivo é lido e conferido antes de travar o perfil: um envio lento ou inválido não segura a trava dos outros.
        using var file = new MemoryStream();
        var checkedFile = await ReadAndCheck(command.Content, file, cancellationToken);
        if (checkedFile.IsFailure)
        {
            return Result.Failure<VerificationView>(checkedFile.Error);
        }

        var contentType = checkedFile.Value;

        var locked = await profiles.LockForDocumentChange(command.UserId, cancellationToken);
        if (locked.IsFailure)
        {
            return Result.Failure<VerificationView>(locked.Error);
        }

        var profile = locked.Value;
        var now = time.GetUtcNow();

        // A chave é nova a cada envio e nunca usa o nome que a pessoa deu: trocar a foto não sobrescreve a anterior,
        // então se esta transação for desfeita o documento continua apontando para uma foto que existe.
        var key = $"verification/{command.UserId:N}/{type.Value}/{Guid.NewGuid():N}";

        file.Position = 0;
        await storage.Put(key, file, contentType, cancellationToken);

        try
        {
            var existing = await documents.Find(command.UserId, type.Value, cancellationToken);
            if (existing is null)
            {
                await documents.Add(
                    VerificationDocument.Create(command.UserId, type.Value, key, contentType, file.Length, command.FileName, now),
                    cancellationToken);
            }
            else
            {
                var replacedKey = existing.StorageKey;
                existing.Replace(key, contentType, file.Length, command.FileName, now);
                await documents.Update(existing, cancellationToken);
                await discards.Add(replacedKey, now, cancellationToken);
            }

            return VerificationViews.Of(profile, await documents.List(command.UserId, cancellationToken));
        }
#pragma warning disable CA1031 // Caminho de erro: apagar o arquivo novo nunca pode esconder a falha que o motivou.
        catch (Exception)
#pragma warning restore CA1031
        {
            await storage.DeleteQuietly(
                key,
                exception => MarketplaceLog.UploadedDocumentNotDeleted(logger, exception.GetType().Name));
            throw;
        }
    }

    /// <summary>Lê o arquivo para a memória, até o limite, e devolve o tipo real dele (ou o erro de tamanho ou de formato).</summary>
    private static async Task<Result<string>> ReadAndCheck(Stream source, MemoryStream destination, CancellationToken cancellationToken)
    {
        if (!await source.ReadWithin(DocumentImage.MaxBytes, destination, cancellationToken))
        {
            return Result.Failure<string>(MarketplaceErrors.DocumentTooLarge);
        }

        var size = DocumentImage.CheckSize(destination.Length);
        if (size.IsFailure)
        {
            return Result.Failure<string>(size.Error);
        }

        var header = destination.GetBuffer().AsSpan(0, (int)Math.Min(DocumentImage.HeaderLength, destination.Length));
        return DocumentImage.ContentTypeOf(header);
    }
}
