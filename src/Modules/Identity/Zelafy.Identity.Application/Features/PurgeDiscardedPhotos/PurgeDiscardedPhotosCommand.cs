using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.PurgeDiscardedPhotos;

/// <summary>
/// Apaga do armazenamento as fotos de perfil que foram trocadas ou removidas. É chamado depois que a troca ou a remoção
/// já foi confirmada, e apaga também o que tenha sobrado de uma chamada que caiu no meio. A resposta é quantas saíram.
/// </summary>
public sealed record PurgeDiscardedPhotosCommand : ICommand<int>;
