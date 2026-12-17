using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class ProfessionalProfileConfiguration : IEntityTypeConfiguration<ProfessionalProfile>
{
    public void Configure(EntityTypeBuilder<ProfessionalProfile> profile)
    {
        profile.ToTable("professional_profiles");

        // Um perfil por pessoa: a chave é o id do usuário do Identity. Sem chave estrangeira de propósito: cada módulo
        // é dono do seu schema, e o vínculo entre eles é só o id.
        profile.HasKey(p => p.UserId);
        profile.Property(p => p.UserId).ValueGeneratedNever();

        // Serviços e cidades são conjuntos de códigos: uma coluna de lista (text[]) cada, como os papéis do usuário.
        profile.PrimitiveCollection(p => p.Services).HasField("_services");
        profile.PrimitiveCollection(p => p.Cities).HasField("_cities");

        // O texto vazio é "não escreveu": a coluna nunca é nula.
        profile.Property(p => p.About).HasMaxLength(ProfessionalAbout.MaxLength).IsRequired();

        // Propriedades só com get não entram no modelo por convenção: o construtor privado precisa delas mapeadas.
        profile.Property(p => p.CreatedAt);
        profile.Property(p => p.UpdatedAt);

        // A verificação dos documentos. O estado é guardado pelo nome (legível em uma consulta e a salvo de a ordem do
        // enum mudar); o motivo do pedido de ajuste é vazio quando não há; os instantes são nulos até acontecerem.
        profile.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        profile.Property(p => p.ReviewNote).HasMaxLength(ReviewNotes.MaxLength).IsRequired();
        profile.Property(p => p.SubmittedAt);
        profile.Property(p => p.ReviewedAt);

        // Quem da equipe decidiu: o id do usuário do Identity, sem chave estrangeira (o vínculo entre módulos é só o id).
        profile.Property(p => p.ReviewedBy);
    }
}
