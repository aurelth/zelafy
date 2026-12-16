using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class VerificationDocumentConfiguration : IEntityTypeConfiguration<VerificationDocument>
{
    public void Configure(EntityTypeBuilder<VerificationDocument> document)
    {
        document.ToTable("verification_documents");

        // Um documento de cada tipo por pessoa: enviar de novo troca a linha. Sem chave estrangeira, como no perfil: o
        // vínculo com o Identity é só o id.
        document.HasKey(d => new { d.UserId, d.Type });
        document.Property(d => d.UserId).ValueGeneratedNever();
        document.Property(d => d.Type).HasMaxLength(20).ValueGeneratedNever();

        document.Property(d => d.StorageKey).HasMaxLength(200).IsRequired();
        document.Property(d => d.ContentType).HasMaxLength(20).IsRequired();
        document.Property(d => d.SizeBytes);
        document.Property(d => d.FileName).HasMaxLength(DocumentFileName.MaxLength).IsRequired();
        document.Property(d => d.UploadedAt);
    }
}
