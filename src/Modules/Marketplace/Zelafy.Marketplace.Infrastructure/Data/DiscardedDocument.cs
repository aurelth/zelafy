namespace Zelafy.Marketplace.Infrastructure.Data;

/// <summary>Uma linha da lista de arquivos por apagar (<c>IDiscardedDocumentRepository</c>): só a chave e quando deixou de valer.</summary>
internal sealed class DiscardedDocument(string storageKey, DateTimeOffset discardedAt)
{
    public string StorageKey { get; } = storageKey;

    public DateTimeOffset DiscardedAt { get; } = discardedAt;
}
