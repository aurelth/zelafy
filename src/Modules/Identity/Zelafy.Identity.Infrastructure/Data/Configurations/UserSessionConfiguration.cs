using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    // SHA-256 em hexadecimal.
    internal const int TokenHashLength = 64;

    public void Configure(EntityTypeBuilder<UserSession> session)
    {
        session.ToTable("user_sessions");
        session.HasKey(s => s.Id);
        session.Property(s => s.Id).ValueGeneratedNever();
        session.Property(s => s.TokenHash).HasMaxLength(TokenHashLength).IsRequired();

        // Propriedades só com get não entram no modelo por convenção: o construtor privado precisa delas mapeadas.
        session.Property(s => s.CreatedAt);
        session.Property(s => s.ExpiresAt);
        session.HasIndex(s => s.TokenHash).IsUnique();
        session.HasIndex(s => s.FamilyId);

        session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
