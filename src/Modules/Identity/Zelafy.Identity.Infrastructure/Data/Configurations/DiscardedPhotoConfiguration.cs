using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Zelafy.Identity.Infrastructure.Data.Configurations;

internal sealed class DiscardedPhotoConfiguration : IEntityTypeConfiguration<DiscardedPhoto>
{
    public void Configure(EntityTypeBuilder<DiscardedPhoto> photo)
    {
        photo.ToTable("discarded_photos");

        // A chave do arquivo já é única (nasce de um id novo a cada envio): serve de chave da linha.
        photo.HasKey(p => p.StorageKey);
        photo.Property(p => p.StorageKey).HasMaxLength(200).ValueGeneratedNever();
        photo.Property(p => p.DiscardedAt);

        // A limpeza lê as mais antigas primeiro.
        photo.HasIndex(p => p.DiscardedAt);
    }
}
