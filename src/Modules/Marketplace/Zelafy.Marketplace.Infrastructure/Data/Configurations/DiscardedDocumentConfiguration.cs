using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class DiscardedDocumentConfiguration : IEntityTypeConfiguration<DiscardedDocument>
{
    public void Configure(EntityTypeBuilder<DiscardedDocument> discarded)
    {
        discarded.ToTable("discarded_documents");

        // A chave do arquivo já é única (nasce de um Guid novo a cada envio): serve de chave da linha.
        discarded.HasKey(d => d.StorageKey);
        discarded.Property(d => d.StorageKey).HasMaxLength(200).ValueGeneratedNever();
        discarded.Property(d => d.DiscardedAt);

        // A limpeza lê as mais antigas primeiro.
        discarded.HasIndex(d => d.DiscardedAt);
    }
}
