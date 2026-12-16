using Zelafy.Marketplace.Application.Features.GetProfessionalProfile;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application;

/// <summary>Monta o <see cref="ProfessionalProfileView"/> a partir do perfil: um lugar só para a consulta e o salvar mostrarem o mesmo.</summary>
internal static class ProfessionalProfileViews
{
    public static ProfessionalProfileView Of(ProfessionalProfile profile)
        => new(profile.Services, profile.Cities, profile.About, profile.UpdatedAt);
}
