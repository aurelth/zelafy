using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.TakeDownProfilePhoto;

/// <summary>
/// A equipe tira a foto de perfil de uma pessoa (imprópria, ou que não a mostra). A pessoa vê o aviso em "Editar perfil" e
/// pode enviar outra. Quem não tem foto continua como está (pode ser repetido). Só o painel do Admin chama.
/// </summary>
public sealed record TakeDownProfilePhotoCommand(Guid UserId) : ICommand;
