using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data.Configurations;

internal static class PhoneNumberConversion
{
    // +55 e 11 dígitos.
    private const int E164Length = 14;

    /// <summary>
    /// O celular vai ao banco como texto E.164 e volta pelo mesmo caminho de validação do domínio: um valor que o
    /// domínio não aceitaria nunca vira um <see cref="PhoneNumber"/>.
    /// </summary>
    public static PropertyBuilder<PhoneNumber> AsE164(this PropertyBuilder<PhoneNumber> property)
        => property
            .HasConversion(
                phone => phone.E164,
                stored => PhoneNumber.Create(stored).Value)
            .HasMaxLength(E164Length)
            .IsRequired();
}
