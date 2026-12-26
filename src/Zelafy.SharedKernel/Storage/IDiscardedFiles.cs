namespace Zelafy.SharedKernel.Storage;

/// <summary>
/// Os arquivos de um módulo que deixaram de valer (trocados ou removidos) e ainda precisam ser apagados do
/// armazenamento. A linha entra na mesma transação que tira o arquivo do banco; o arquivo só é apagado depois que a
/// transação confirmou. Assim uma transação desfeita nunca deixa uma linha apontando para um arquivo que já não existe,
/// e um arquivo que sobra por uma queda no meio do caminho é apagado na próxima limpeza.
/// </summary>
public interface IDiscardedFiles
{
    Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>As chaves ainda por apagar, as mais antigas primeiro, até o limite.</summary>
    Task<IReadOnlyList<string>> ListPending(int limit, CancellationToken cancellationToken);

    /// <summary>Dá a chave por apagada; não faz nada se ela não está na lista.</summary>
    Task Complete(string storageKey, CancellationToken cancellationToken);
}

public static class DiscardedFilesExtensions
{
    /// <summary>Quantos arquivos uma limpeza apaga: o que passar disso fica para a próxima.</summary>
    public const int BatchSize = 50;

    /// <summary>
    /// Apaga do armazenamento o que está na lista e devolve quantos saíram. Um arquivo que não saiu não impede os outros:
    /// quem chama é avisado por <paramref name="onFailure"/> e ele continua na lista para a próxima limpeza.
    /// </summary>
    public static async Task<int> Purge(
        this IDiscardedFiles discards,
        IFileStorage storage,
        Action<Exception> onFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(discards);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(onFailure);

        var purged = 0;

        foreach (var key in await discards.ListPending(BatchSize, cancellationToken))
        {
            try
            {
                await storage.Delete(key, cancellationToken);
            }
#pragma warning disable CA1031 // Um arquivo que não saiu não pode impedir os outros.
            catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
            {
                onFailure(exception);
                continue;
            }

            await discards.Complete(key, cancellationToken);
            purged++;
        }

        return purged;
    }
}
