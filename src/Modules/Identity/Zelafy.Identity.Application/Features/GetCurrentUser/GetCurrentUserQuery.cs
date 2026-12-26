using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application.Features.GetCurrentUser;

/// <summary>Quem é o usuário da sessão. O <paramref name="UserId"/> vem do token de acesso, já validado pela API.</summary>
public sealed record GetCurrentUserQuery(Guid UserId) : IQuery<CurrentUser>;

/// <summary>
/// O que a própria pessoa pode ver de si. O celular vem com máscara: nem para o dono a tela precisa do número inteiro.
/// <paramref name="Name"/> é nulo e <paramref name="Roles"/> é vazio até o cadastro ser concluído. <paramref name="PhotoId"/> diz qual
/// é a foto de perfil (nulo sem foto) e <paramref name="PhotoRemovedByTeam"/> que a equipe tirou a última.
/// </summary>
public sealed record CurrentUser(
    Guid Id,
    string MaskedPhone,
    string? Name,
    IReadOnlyList<string> Roles,
    bool ProfileComplete,
    DateTimeOffset CreatedAt,
    Guid? PhotoId,
    bool PhotoRemovedByTeam);
