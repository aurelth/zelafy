using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class WaitingListConfiguration : IEntityTypeConfiguration<WaitingListEntry>
{
    public void Configure(EntityTypeBuilder<WaitingListEntry> entry)
    {
        entry.ToTable("waiting_list");
        entry.HasKey(e => new { e.UserId, e.IbgeCode });
        entry.Property(e => e.UserId).ValueGeneratedNever();
        entry.Property(e => e.IbgeCode).ValueGeneratedNever();
        entry.Property(e => e.CreatedAt);

        // Quando a cidade for ligada, a lista é lida por ela.
        entry.HasIndex(e => e.IbgeCode);
    }
}
