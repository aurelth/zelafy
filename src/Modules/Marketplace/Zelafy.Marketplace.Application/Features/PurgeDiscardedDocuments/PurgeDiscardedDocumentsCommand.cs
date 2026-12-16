using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;

/// <summary>
/// Apaga do armazenamento os arquivos de documentos que foram trocados ou removidos. É chamado depois que a troca ou a
/// remoção já foi confirmada, e de novo sempre que sobrar algo de uma chamada que caiu no meio. A resposta é quantos
/// arquivos foram apagados nesta chamada.
/// </summary>
public sealed record PurgeDiscardedDocumentsCommand : ICommand<int>;
