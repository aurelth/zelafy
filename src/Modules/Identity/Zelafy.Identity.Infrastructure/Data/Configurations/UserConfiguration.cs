using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Data.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> user)
    {
        user.ToTable("users");
        user.HasKey(u => u.Id);
        user.Property(u => u.Id).ValueGeneratedNever();
        user.Property(u => u.Phone).AsE164();

        // Propriedades só com get não entram no modelo por convenção: o construtor privado precisa delas mapeadas.
        user.Property(u => u.CreatedAt);
        user.HasIndex(u => u.Phone).IsUnique();
    }
}
