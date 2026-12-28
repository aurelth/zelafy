using System.Buffers.Binary;

namespace Zelafy.SharedKernel.Images;

/// <summary>
/// Remonta uma foto JPEG só com o que o desenho dela precisa: tudo o que não é imagem (o lugar e o aparelho em que foi
/// tirada, comentários, miniaturas, qualquer coisa colada depois do fim) fica de fora. A tela já manda sem isso; o
/// servidor não depende dela.
/// </summary>
public static class JpegPhoto
{
    public const string ContentType = "image/jpeg";

    private const byte Prefix = 0xFF;
    private const byte StartOfImage = 0xD8;
    private const byte EndOfImage = 0xD9;
    private const byte StartOfScan = 0xDA;
    private const byte HuffmanTables = 0xC4;
    private const byte QuantizationTables = 0xDB;
    private const byte RestartInterval = 0xDD;
    private const byte Comment = 0xFE;

    /// <summary>
    /// A foto limpa, ou nulo se não for um JPEG inteiro, de um quadro só, que os navegadores mostram e com a largura e a
    /// altura (nesta ordem) que <paramref name="accepts"/> aceita.
    /// </summary>
    public static byte[]? Clean(ReadOnlySpan<byte> file, Func<int, int, bool> accepts)
    {
        ArgumentNullException.ThrowIfNull(accepts);

        if (file.Length < 4 || file[0] != Prefix || file[1] != StartOfImage)
        {
            return null;
        }

        using var clean = new MemoryStream(file.Length);
        clean.Write(file[..2]);

        var position = 2;
        var hasFrame = false;
        var hasScan = false;

        while (TryReadMarker(file, ref position, out var marker))
        {
            if (marker == EndOfImage)
            {
                clean.Write([Prefix, EndOfImage]);
                return hasScan ? clean.ToArray() : null;
            }

            if (!TryReadSegment(file, position, out var segment))
            {
                return null;
            }

            position += segment.Length;

            if (IsMetadata(marker))
            {
                continue;
            }

            if (IsFrame(marker))
            {
                // Um quadro só: é o que diz o tamanho da foto.
                if (hasFrame || !IsAcceptedFrame(segment, accepts))
                {
                    return null;
                }

                hasFrame = true;
            }
            else if (marker == StartOfScan)
            {
                if (!hasFrame)
                {
                    return null;
                }

                hasScan = true;
            }
            else if (marker is not (HuffmanTables or QuantizationTables or RestartInterval))
            {
                return null;
            }

            clean.Write([Prefix, marker]);
            clean.Write(segment);

            if (marker == StartOfScan)
            {
                var end = EndOfScan(file, position);
                clean.Write(file[position..end]);
                position = end;
            }
        }

        // Acabou sem a marca de fim: a foto veio cortada.
        return null;
    }

    /// <summary>Lê a próxima marca (0xFF e o código), pulando o enchimento de 0xFF que o formato permite.</summary>
    private static bool TryReadMarker(ReadOnlySpan<byte> file, ref int position, out byte marker)
    {
        marker = 0;
        if (position >= file.Length || file[position] != Prefix)
        {
            return false;
        }

        while (position < file.Length && file[position] == Prefix)
        {
            position++;
        }

        if (position >= file.Length)
        {
            return false;
        }

        marker = file[position++];
        return true;
    }

    /// <summary>O bloco que segue a marca: dois bytes com o tamanho (que os conta) e o conteúdo.</summary>
    private static bool TryReadSegment(ReadOnlySpan<byte> file, int position, out ReadOnlySpan<byte> segment)
    {
        segment = default;
        if (position + 2 > file.Length)
        {
            return false;
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(file[position..]);
        if (length < 2 || position + length > file.Length)
        {
            return false;
        }

        segment = file.Slice(position, length);
        return true;
    }

    /// <summary>Os blocos que guardam informação sobre a foto, e não a foto: APP0 a APP15 e o comentário.</summary>
    private static bool IsMetadata(byte marker) => marker is >= 0xE0 and <= 0xEF or Comment;

    /// <summary>Os três tipos de quadro que os navegadores mostram: o básico, o estendido e o progressivo.</summary>
    private static bool IsFrame(byte marker) => marker is 0xC0 or 0xC1 or 0xC2;

    // Tamanho (2), precisão (1), altura (2), largura (2) e número de cores (1).
    private static bool IsAcceptedFrame(ReadOnlySpan<byte> segment, Func<int, int, bool> accepts)
    {
        if (segment.Length < 8)
        {
            return false;
        }

        var height = BinaryPrimitives.ReadUInt16BigEndian(segment[3..]);
        var width = BinaryPrimitives.ReadUInt16BigEndian(segment[5..]);
        return segment[2] == 8 && segment[7] is 1 or 3 && accepts(width, height);
    }

    /// <summary>Onde acabam os dados da imagem: na próxima marca que não seja um 0xFF escapado (0xFF00) nem um reinício (0xFFD0 a 0xFFD7).</summary>
    private static int EndOfScan(ReadOnlySpan<byte> file, int position)
    {
        while (position + 1 < file.Length)
        {
            if (file[position] == Prefix && file[position + 1] is not (0x00 or (>= 0xD0 and <= 0xD7)))
            {
                return position;
            }

            position++;
        }

        return file.Length;
    }
}
