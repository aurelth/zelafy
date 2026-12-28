using Zelafy.SharedKernel.Images;

namespace Zelafy.Marketplace.Domain.Orders;

/// <summary>Uma foto do pedido: a posição (a partir de 1) e onde o arquivo está guardado.</summary>
public sealed class OrderPhoto(Guid orderId, int position, string storageKey, long sizeBytes)
{
    public const int MaxPerOrder = 5;

    /// <summary>A tela diminui a foto antes de mandar (1600 pontos no lado maior): isto é a folga.</summary>
    public const long MaxBytes = 3 * 1024 * 1024;

    public const int MinSide = 16;

    public const int MaxSide = 4096;

    public Guid OrderId { get; } = orderId;

    public int Position { get; } = position;

    public string StorageKey { get; } = storageKey;

    public long SizeBytes { get; } = sizeBytes;

    /// <summary>
    /// A foto sem o que não é imagem, ou nulo se não serve. É a casa da pessoa: o lugar gravado no arquivo não pode chegar aos
    /// profissionais, que só veem o bairro.
    /// </summary>
    public static byte[]? Clean(ReadOnlySpan<byte> file)
        => JpegPhoto.Clean(file, (width, height) => width is >= MinSide and <= MaxSide && height is >= MinSide and <= MaxSide);
}
