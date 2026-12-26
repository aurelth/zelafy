namespace Zelafy.Identity.Infrastructure.Data;

/// <summary>Uma linha da lista de fotos por apagar (<c>IDiscardedPhotoRepository</c>): só a chave e quando deixou de valer.</summary>
internal sealed class DiscardedPhoto(string storageKey, DateTimeOffset discardedAt)
{
    public string StorageKey { get; } = storageKey;

    public DateTimeOffset DiscardedAt { get; } = discardedAt;
}
