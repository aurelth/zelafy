using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class NoticeConfiguration : IEntityTypeConfiguration<Notice>
{
    public void Configure(EntityTypeBuilder<Notice> notice)
    {
        notice.ToTable("notices");

        notice.HasKey(n => n.Id);
        notice.Property(n => n.Id).ValueGeneratedNever();

        // A pessoa avisada é o id do usuário do Identity, sem chave estrangeira (o vínculo entre módulos é só o id).
        notice.Property(n => n.UserId);

        // O tipo é guardado pelo nome (legível em uma consulta e a salvo de a ordem do enum mudar).
        notice.Property(n => n.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();

        notice.Property(n => n.IbgeCode);
        notice.Property(n => n.OrderId);
        notice.Property(n => n.CreatedAt);
        notice.Property(n => n.Attempts);
        notice.Property(n => n.LastAttemptAt);
        notice.Property(n => n.SentAt);
        notice.Property(n => n.GaveUpAt);

        // A rotina de envio só olha os pendentes, os mais antigos primeiro: o índice só tem essas linhas.
        notice.HasIndex(n => n.CreatedAt).HasFilter("sent_at IS NULL AND gave_up_at IS NULL");

        // Quantos pedidos novos um profissional já soube hoje.
        notice.HasIndex(n => new { n.UserId, n.CreatedAt }).HasFilter("kind = 'NewOrder'");
    }
}
