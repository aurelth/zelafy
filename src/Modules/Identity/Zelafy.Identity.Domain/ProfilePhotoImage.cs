using Zelafy.SharedKernel.Images;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>
/// O que vale como foto de perfil no servidor: um JPEG quadrado e pequeno, que é o que a tela manda depois do recorte. A
/// foto do profissional é pública, então ela é guardada sem o lugar e o aparelho em que foi tirada (<see cref="JpegPhoto"/>).
/// </summary>
public static class ProfilePhotoImage
{
    public const string ContentType = JpegPhoto.ContentType;

    /// <summary>Folga para um quadrado de até <see cref="MaxSide"/> pontos com boa qualidade; a tela manda 512.</summary>
    public const long MaxBytes = 1024 * 1024;

    public const int MinSide = 128;

    public const int MaxSide = 1024;

    /// <summary>A foto limpa, ou <see cref="IdentityErrors.PhotoFormatInvalid"/> se não for um JPEG inteiro, quadrado e do tamanho certo.</summary>
    public static Result<byte[]> Clean(ReadOnlySpan<byte> file)
        => JpegPhoto.Clean(file, (width, height) => width == height && width is >= MinSide and <= MaxSide) is { } clean
            ? clean
            : Result.Failure<byte[]>(IdentityErrors.PhotoFormatInvalid);
}
