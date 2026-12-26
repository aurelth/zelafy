using Zelafy.SharedKernel.Storage;

namespace Zelafy.Storage;

/// <summary>
/// O armazenamento de quem não configurou nenhum: guardar e abrir falham com uma mensagem que diz o que falta, em
/// vez de fingir. Apagar não faz nada (não há nada guardado).
/// </summary>
internal sealed class UnconfiguredFileStorage : IFileStorage
{
    public Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
        => throw new InvalidOperationException(
            $"Nenhum armazenamento de arquivos foi configurado ({FileStorageOptions.SectionName}:Storage).");

    public Task<Stream?> Open(string key, CancellationToken cancellationToken)
        => throw new InvalidOperationException(
            $"Nenhum armazenamento de arquivos foi configurado ({FileStorageOptions.SectionName}:Storage).");

    public Task Delete(string key, CancellationToken cancellationToken) => Task.CompletedTask;
}
