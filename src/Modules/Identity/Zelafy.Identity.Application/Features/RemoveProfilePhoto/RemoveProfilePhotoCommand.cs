using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.RemoveProfilePhoto;

/// <summary>
/// A própria pessoa tira a foto de perfil; no lugar dela voltam as iniciais do nome. Quem não tem foto continua como
/// está (pode ser repetido). O <paramref name="UserId"/> vem do token de acesso, já validado pela API.
/// </summary>
public sealed record RemoveProfilePhotoCommand(Guid UserId) : ICommand<CurrentUser>;
