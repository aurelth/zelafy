using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application.Features.GetProfessionalProfile;

/// <summary>O perfil de profissional da própria pessoa. O <paramref name="UserId"/> vem do token de acesso, já validado pela API.</summary>
public sealed record GetProfessionalProfileQuery(Guid UserId) : IQuery<ProfessionalProfileView>;

/// <summary>
/// O perfil como a própria pessoa o vê: os códigos dos serviços e das cidades que ela escolheu e que estão
/// ligados no catálogo (os desligados ficam guardados, mas ela não os vê), o
/// "Sobre você" (vazio se não escreveu), quando foi trocado pela última vez e a situação da verificação dos documentos.
/// </summary>
public sealed record ProfessionalProfileView(
    IReadOnlyList<string> Services,
    IReadOnlyList<string> Cities,
    string About,
    DateTimeOffset UpdatedAt,
    VerificationView Verification);
