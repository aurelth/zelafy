using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data.Configurations;

internal sealed class LoginChallengeConfiguration : IEntityTypeConfiguration<LoginChallenge>
{
    // HMAC-SHA256 em hexadecimal.
    internal const int CodeHashLength = 64;

    public void Configure(EntityTypeBuilder<LoginChallenge> challenge)
    {
        challenge.ToTable("login_challenges");
        challenge.HasKey(c => c.Id);
        challenge.Property(c => c.Id).ValueGeneratedNever();
        challenge.Property(c => c.Phone).AsE164();
        challenge.Property(c => c.CodeHash).HasMaxLength(CodeHashLength).IsRequired();

        // Propriedades só com get não entram no modelo por convenção: o construtor privado precisa delas mapeadas.
        challenge.Property(c => c.CreatedAt);
        challenge.Property(c => c.ExpiresAt);

        // O desafio mais recente do celular e os pedidos da última hora saem deste índice.
        challenge.HasIndex(c => new { c.Phone, c.CreatedAt });

        // O teto global de SMS conta os desafios de todos os celulares por data.
        challenge.HasIndex(c => c.CreatedAt);
    }
}
