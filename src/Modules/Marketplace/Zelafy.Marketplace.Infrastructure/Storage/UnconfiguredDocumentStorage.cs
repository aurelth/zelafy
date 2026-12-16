using Zelafy.Marketplace.Application.Abstractions;

namespace Zelafy.Marketplace.Infrastructure.Storage;

/// <summary>
/// O armazenamento de quem não configurou nenhum: guardar falha com uma mensagem que diz o que falta, em vez de
/// fingir que guardou. Apagar não faz nada (não há nada guardado).
/// </summary>
internal sealed class UnconfiguredDocumentStorage : IDocumentStorage
{
    public Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
        => throw new InvalidOperationException(
            $"Nenhum armazenamento de documentos foi configurado ({DocumentStorageOptions.SectionName}:Storage).");

    public Task Delete(string key, CancellationToken cancellationToken) => Task.CompletedTask;
}
