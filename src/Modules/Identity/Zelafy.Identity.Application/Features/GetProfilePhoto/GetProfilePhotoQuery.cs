using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.GetProfilePhoto;

/// <summary>
/// A foto de perfil de uma pessoa. Quem pode vê-la é decidido na rota: a própria pessoa, o painel do Admin e o cliente
/// que recebeu uma proposta dela.
/// </summary>
public sealed record GetProfilePhotoQuery(Guid UserId) : IQuery<ProfilePhotoContent>;

/// <summary>A foto aberta para leitura. Quem recebe é dono do fluxo e o descarta: entregá-la ao navegador já faz isso.</summary>
public sealed record ProfilePhotoContent(Stream Content, string ContentType);
