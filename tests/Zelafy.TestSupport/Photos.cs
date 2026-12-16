namespace Zelafy.TestSupport;

/// <summary>Fotos mínimas, só com o começo certo: o que o módulo confere para saber se é JPG ou PNG são os primeiros bytes.</summary>
public static class Photos
{
    public static byte[] Jpeg(int length = 64) => Fill([0xFF, 0xD8, 0xFF, 0xE0], length);

    public static byte[] Png(int length = 64) => Fill([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], length);

    private static byte[] Fill(byte[] header, int length)
    {
        var bytes = new byte[length];
        header.CopyTo(bytes, 0);
        return bytes;
    }
}
