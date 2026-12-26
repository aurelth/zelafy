namespace Zelafy.SharedKernel.Storage;

/// <summary>O que todo envio de arquivo faz antes e depois de guardar, num lugar só para os módulos não repetirem.</summary>
public static class Uploads
{
    private const int CopyBufferSize = 81920;

    /// <summary>
    /// Lê o envio para a memória e diz se ele cabe em <paramref name="maxBytes"/>. Quem sabe o tamanho de antemão é
    /// recusado sem ler um byte; dos outros é lido no máximo um byte além do limite, o suficiente para saber que passou.
    /// </summary>
    public static async Task<bool> ReadWithin(
        this Stream source,
        long maxBytes,
        MemoryStream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        if (source.CanSeek && source.Length - source.Position > maxBytes)
        {
            return false;
        }

        var buffer = new byte[CopyBufferSize];
        while (destination.Length <= maxBytes)
        {
            var wanted = (int)Math.Min(buffer.Length, maxBytes + 1 - destination.Length);
            var read = await source.ReadAsync(buffer.AsMemory(0, wanted), cancellationToken);
            if (read == 0)
            {
                break;
            }

            destination.Write(buffer, 0, read);
        }

        return destination.Length <= maxBytes;
    }

    /// <summary>
    /// Apaga o arquivo de um envio que não chegou a valer. É caminho de erro: se nem apagar der certo, quem chama é
    /// avisado por <paramref name="onFailure"/>, e a falha que motivou a limpeza continua sendo a que aparece.
    /// </summary>
    public static async Task DeleteQuietly(this IFileStorage storage, string key, Action<Exception> onFailure)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(onFailure);

        try
        {
            await storage.Delete(key, CancellationToken.None);
        }
#pragma warning disable CA1031 // A limpeza é no melhor esforço e nunca pode esconder a falha que a motivou.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            onFailure(exception);
        }
    }
}
