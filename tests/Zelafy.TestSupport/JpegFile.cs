namespace Zelafy.TestSupport;

/// <summary>
/// Monta um JPEG bloco a bloco, com a estrutura de um arquivo de verdade: o que os testes da foto de perfil precisam para
/// pôr (ou tirar) cada parte. Os dados da imagem são inventados: quem lê aqui é o conferente do módulo, não uma tela.
/// </summary>
public sealed class JpegFile
{
    /// <summary>Os dados de imagem com o que confunde um leitor apressado: um 0xFF escapado e um reinício no meio.</summary>
    public static readonly byte[] ScanData = [0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56, 0x78];

    private readonly List<byte> _bytes = [0xFF, 0xD8];

    public JpegFile Segment(byte marker, params byte[] content)
    {
        var length = content.Length + 2;
        _bytes.AddRange([0xFF, marker, (byte)(length >> 8), (byte)length, .. content]);
        return this;
    }

    public JpegFile Raw(params byte[] bytes)
    {
        _bytes.AddRange(bytes);
        return this;
    }

    public JpegFile Tables() => Segment(0xDB, new byte[65]).Segment(0xC4, new byte[20]);

    public JpegFile Frame(int width, int height, byte marker = 0xC0, byte precision = 8, byte components = 3)
        => Segment(
            marker,
            [precision, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, components, .. new byte[components * 3]]);

    public JpegFile Scan() => Segment(0xDA, 3, 1, 0, 2, 0x11, 3, 0x11, 0, 63, 0).Raw(ScanData);

    public byte[] End() => [.. _bytes, 0xFF, 0xD9];

    public byte[] Cut() => [.. _bytes];

    /// <summary>Uma foto de perfil como a tela manda: quadrada e sem nada além da imagem.</summary>
    public static byte[] Square(int side = 512) => new JpegFile().Tables().Frame(side, side).Scan().End();

    /// <summary>A mesma foto com o que uma câmera põe: o cabeçalho JFIF, os dados do aparelho e do lugar e um comentário.</summary>
    public static byte[] SquareWithMetadata(string secret, int side = 512)
    {
        var text = System.Text.Encoding.ASCII.GetBytes(secret);
        return new JpegFile()
            .Segment(0xE0, "JFIF\0"u8.ToArray())
            .Segment(0xE1, [.. "Exif\0\0"u8, .. text])
            .Segment(0xED, text)
            .Segment(0xFE, text)
            .Tables()
            .Frame(side, side)
            .Segment(0xEF, text)
            .Scan()
            .End();
    }
}
