using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class ProposalConfiguration : IEntityTypeConfiguration<Proposal>
{
    public void Configure(EntityTypeBuilder<Proposal> proposal)
    {
        proposal.ToTable("proposals");
        proposal.HasKey(p => p.Id);
        proposal.Property(p => p.Id).ValueGeneratedNever();
        proposal.Property(p => p.OrderId);

        // Quem propôs é o id do usuário do Identity, sem chave estrangeira (o vínculo entre módulos é só o id).
        proposal.Property(p => p.ProfessionalId);

        proposal.Property(p => p.PriceCents);
        proposal.Property(p => p.IncludesMaterial);
        proposal.Property(p => p.Details).HasMaxLength(Proposal.MaxDetailsLength).IsRequired();
        proposal.Property(p => p.Date).HasColumnName("offered_date");
        proposal.Property(p => p.Period).HasColumnName("offered_period").HasConversion<string>().HasMaxLength(20);
        proposal.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        proposal.Property(p => p.CreatedAt);
        proposal.Property(p => p.WithdrawnAt);

        proposal.HasOne<Order>().WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);

        // Uma enviada por profissional em cada pedido: a trava do envio já garante, o banco também.
        proposal.HasIndex(p => new { p.OrderId, p.ProfessionalId }).IsUnique().HasFilter("status = 'Sent'");
        proposal.HasIndex(p => new { p.ProfessionalId, p.CreatedAt });
    }
}
