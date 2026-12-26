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

        // O cadastro: nulo (e sem papéis) até a pessoa concluí-lo.
        user.Property(u => u.Name)
            .HasConversion(name => name!.Value, stored => PersonName.Create(stored).Value)
            .HasMaxLength(PersonName.MaxLength);
        user.Property(u => u.TermsVersion).HasMaxLength(User.MaxTermsVersionLength);
        user.Property(u => u.TermsAcceptedAt);

        // Os papéis são um conjunto: uma coluna de lista (text[]), cada papel gravado pelo nome, como as demais enums.
        user.PrimitiveCollection(u => u.Roles).HasField("_roles").ElementType().HasConversion<string>();

        // A foto de perfil: só o id dela. Onde o arquivo está é o domínio que diz, a partir do id.
        user.Property(u => u.PhotoId);
        user.Property(u => u.PhotoRemovedByTeam).HasDefaultValue(false);
        user.Ignore(u => u.PhotoKey);

        // Propriedades só com get não entram no modelo por convenção: o construtor privado precisa delas mapeadas.
        user.Property(u => u.CreatedAt);
        user.HasIndex(u => u.Phone).IsUnique();
    }
}
