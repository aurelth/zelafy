using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application;

/// <summary>
/// O primeiro passo de todo comando da verificação: pegar o perfil da pessoa travado até o fim da transação. É a
/// trava que faz dois comandos da mesma pessoa passarem um de cada vez.
/// </summary>
internal static class ProfileLocks
{
    /// <summary>O perfil travado, ou <see cref="MarketplaceErrors.ProfessionalProfileNotFound"/> se a pessoa ainda não o preencheu.</summary>
    public static async Task<Result<ProfessionalProfile>> LockForUpdate(
        this IProfessionalProfileRepository profiles,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var profile = await profiles.FindForUpdate(userId, cancellationToken);

        return profile is null
            ? Result.Failure<ProfessionalProfile>(MarketplaceErrors.ProfessionalProfileNotFound)
            : Result.Success(profile);
    }

    /// <summary>
    /// O perfil travado, para trocar ou tirar um documento: além do que <see cref="LockForUpdate"/> confere, só vale
    /// enquanto a verificação aceita mudanças (<see cref="MarketplaceErrors.VerificationLocked"/> em análise ou depois de aprovada).
    /// </summary>
    public static async Task<Result<ProfessionalProfile>> LockForDocumentChange(
        this IProfessionalProfileRepository profiles,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var locked = await profiles.LockForUpdate(userId, cancellationToken);

        return locked.IsSuccess && !locked.Value.AcceptsDocumentChanges
            ? Result.Failure<ProfessionalProfile>(MarketplaceErrors.VerificationLocked)
            : locked;
    }
}
