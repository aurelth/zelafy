using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.GetProfilePhoto;

/// <summary>
/// A foto de perfil de uma pessoa. Quem pode vê-la é decidido na rota: hoje a própria pessoa e o painel do Admin; o perfil
/// público do profissional e os pedidos do cliente ainda não existem.
/// </summary>
public sealed record GetProfilePhotoQuery(Guid UserId) : IQuery<ProfilePhotoContent>;

/// <summary>A foto aberta para leitura. Quem recebe é dono do fluxo e o descarta: entregá-la ao navegador já faz isso.</summary>
public sealed record ProfilePhotoContent(Stream Content, string ContentType);
