namespace Zelafy.Marketplace.Domain;

/// <summary>
/// Um documento que o profissional enviou para ser verificado. Há no máximo um por tipo e por pessoa: enviar de novo
/// troca o arquivo. A foto em si fica no armazenamento de arquivos, sob a <see cref="StorageKey"/>; aqui só o que a
/// tela mostra e o que a equipe precisa para achá-la. Como o perfil, não tem ligação de banco com o Identity: o
/// <see cref="UserId"/> é o id do usuário.
/// </summary>
public sealed class VerificationDocument
{
    private VerificationDocument(
        Guid userId,
        string type,
        string storageKey,
        string contentType,
        long sizeBytes,
        string fileName,
        DateTimeOffset uploadedAt)
    {
        UserId = userId;
        Type = type;
        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        FileName = fileName;
        UploadedAt = uploadedAt;
    }

    public Guid UserId { get; }

    /// <summary>O código do documento (<see cref="DocumentTypes"/>).</summary>
    public string Type { get; }

    /// <summary>Onde o arquivo está guardado; gerado pelo sistema, nunca vem do nome que a pessoa deu.</summary>
    public string StorageKey { get; private set; }

    /// <summary>O tipo real do arquivo (<see cref="DocumentImage.Jpeg"/> ou <see cref="DocumentImage.Png"/>).</summary>
    public string ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    /// <summary>O nome que a tela mostra, já normalizado (<see cref="DocumentFileName"/>).</summary>
    public string FileName { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public static VerificationDocument Create(
        Guid userId,
        string type,
        string storageKey,
        string contentType,
        long sizeBytes,
        string? fileName,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("O documento precisa de uma pessoa.", nameof(userId));
        }

        if (DocumentTypes.Parse(type).IsFailure)
        {
            throw new ArgumentException("O tipo do documento não está na lista.", nameof(type));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        return new VerificationDocument(userId, type, storageKey, contentType, sizeBytes, DocumentFileName.Normalize(fileName), now);
    }

    /// <summary>Troca o arquivo por outro do mesmo tipo.</summary>
    public void Replace(string storageKey, string contentType, long sizeBytes, string? fileName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        StorageKey = storageKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        FileName = DocumentFileName.Normalize(fileName);
        UploadedAt = now;
    }
}
