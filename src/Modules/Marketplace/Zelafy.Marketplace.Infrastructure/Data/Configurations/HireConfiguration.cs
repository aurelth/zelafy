using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class HireConfiguration : IEntityTypeConfiguration<Hire>
{
    public void Configure(EntityTypeBuilder<Hire> hire)
    {
        hire.ToTable("hires");
        hire.HasKey(h => h.Id);
        hire.Property(h => h.Id).ValueGeneratedNever();
        hire.Property(h => h.OrderId);
        hire.Property(h => h.ProposalId);

        // Quem foi contratado é o id do usuário do Identity, sem chave estrangeira (o vínculo entre módulos é só o id).
        hire.Property(h => h.ProfessionalId);

        hire.Property(h => h.AmountCents);
        hire.Property(h => h.FeeCents);
        hire.Property(h => h.Method).HasConversion<string>().HasMaxLength(20).IsRequired();
        hire.Property(h => h.Date).HasColumnName("service_date");
        hire.Property(h => h.Period).HasColumnName("service_period").HasConversion<string>().HasMaxLength(20);
        hire.Property(h => h.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        hire.Property(h => h.PixCode).HasMaxLength(1000);
        hire.Property(h => h.CreatedAt);
        hire.Property(h => h.PaidAt);
        hire.Property(h => h.CancelledAt);
        hire.Property(h => h.CancelledBy).HasConversion<string>().HasMaxLength(20);
        hire.Property(h => h.RefundedAt);
        hire.Ignore(h => h.ExpiresAt).Ignore(h => h.CancellableUntil).Ignore(h => h.NeedsRefund);

        // O histórico do dinheiro não some junto com o pedido.
        hire.HasOne<Order>().WithMany().HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Restrict);
        hire.HasOne<Proposal>().WithMany().HasForeignKey(h => h.ProposalId).OnDelete(DeleteBehavior.Restrict);

        // Uma à espera ou paga por pedido: a trava já garante, o banco também.
        hire.HasIndex(h => h.OrderId).IsUnique().HasFilter("status IN ('AwaitingPayment', 'Paid')").HasDatabaseName("ix_hires_current_order");
        hire.HasIndex(h => new { h.OrderId, h.CreatedAt });
        hire.HasIndex(h => new { h.ProfessionalId, h.Date });

        // A rotina só olha as que não estão em dia.
        hire.HasIndex(h => h.CreatedAt)
            .HasFilter("status = 'AwaitingPayment' OR (status = 'Cancelled' AND refunded_at IS NULL)")
            .HasDatabaseName("ix_hires_unsettled");
    }
}
