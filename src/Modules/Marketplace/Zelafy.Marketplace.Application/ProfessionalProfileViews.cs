using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application;

/// <summary>Monta o <see cref="ProfessionalProfileView"/> a partir do perfil e dos documentos: um lugar só para a consulta e o salvar mostrarem o mesmo.</summary>
internal static class ProfessionalProfileViews
{
    public static ProfessionalProfileView Of(ProfessionalProfile profile, IReadOnlyList<VerificationDocument> documents, ProfileOptions options)
        => new(Active(profile.Services, options.Services), Active(profile.Cities, options.Cities), profile.About, profile.UpdatedAt, VerificationViews.Of(profile, documents));

    private static IReadOnlyList<string> Active(IReadOnlyList<string> held, IReadOnlyList<CatalogOption> options)
        => [.. options.Where(option => option.IsActive && held.Contains(option.Code)).Select(option => option.Code)];
}
