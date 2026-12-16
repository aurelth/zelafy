using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O que vale como foto de documento: JPG ou PNG, até 10 MB. O formato é conferido pelos primeiros bytes do próprio
/// arquivo, nunca pelo tipo ou pela extensão que o navegador diz (quem manda o arquivo manda também o rótulo): o tipo
/// guardado é o que o arquivo realmente é.
/// </summary>
public static class DocumentImage
{
    public const long MaxBytes = 10L * 1024 * 1024;

    public const string Jpeg = "image/jpeg";

    public const string Png = "image/png";

    /// <summary>Quantos bytes do começo do arquivo bastam para reconhecer os formatos aceitos.</summary>
    public const int HeaderLength = 8;

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Confere o tamanho antes de ler o arquivo: vazio não é foto e mais de 10 MB não é aceito.</summary>
    public static Result CheckSize(long length)
    {
        if (length <= 0)
        {
            return Result.Failure(MarketplaceErrors.DocumentFormatInvalid);
        }

        return length > MaxBytes ? Result.Failure(MarketplaceErrors.DocumentTooLarge) : Result.Success();
    }

    /// <summary>O tipo real do arquivo (<see cref="Jpeg"/> ou <see cref="Png"/>) pelos primeiros bytes, ou <see cref="MarketplaceErrors.DocumentFormatInvalid"/>.</summary>
    public static Result<string> ContentTypeOf(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(JpegSignature))
        {
            return Result.Success(Jpeg);
        }

        return header.StartsWith(PngSignature)
            ? Result.Success(Png)
            : Result.Failure<string>(MarketplaceErrors.DocumentFormatInvalid);
    }
}
