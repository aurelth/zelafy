using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> order)
    {
        order.ToTable("orders");
        order.HasKey(o => o.Id);
        order.Property(o => o.Id).ValueGeneratedNever();

        // Quem pediu é o id do usuário do Identity, sem chave estrangeira (o vínculo entre módulos é só o id).
        order.Property(o => o.ClientId);

        // Os nomes são uma cópia; os códigos ligam o pedido ao catálogo, de onde nada se apaga.
        order.Property(o => o.CategoryCode).HasMaxLength(CatalogCodes.MaxLength).IsRequired();
        order.Property(o => o.CategoryName).HasMaxLength(ServiceCategory.MaxNameLength).IsRequired();
        order.Property(o => o.CategoryIcon).HasMaxLength(CatalogIcons.MaxLength).IsRequired();
        order.Property(o => o.ServiceCode).HasMaxLength(CatalogCodes.MaxLength).IsRequired();
        order.Property(o => o.ServiceName).HasMaxLength(CatalogService.MaxNameLength).IsRequired();

        // As respostas são lidas e escritas inteiras, nunca procuradas: um documento só.
        order.Property(o => o.Answers)
            .HasColumnType("jsonb")
            .HasConversion(
                answers => JsonSerializer.Serialize(answers, JsonSerializerOptions.Web),
                json => JsonSerializer.Deserialize<List<OrderAnswer>>(json, JsonSerializerOptions.Web)!,
                new ValueComparer<IReadOnlyList<OrderAnswer>>(
                    (left, right) => ReferenceEquals(left, right),
                    answers => answers.Count,
                    answers => answers))
            .IsRequired();

        order.ComplexProperty(o => o.Address, address =>
        {
            address.Property(a => a.PostalCode).HasColumnName("postal_code").HasMaxLength(8);
            address.Property(a => a.Street).HasColumnName("street").HasMaxLength(OrderAddress.MaxStreetLength);
            address.Property(a => a.Number).HasColumnName("number").HasMaxLength(OrderAddress.MaxNumberLength);
            address.Property(a => a.Complement).HasColumnName("complement").HasMaxLength(OrderAddress.MaxComplementLength);
            address.Property(a => a.Neighborhood).HasColumnName("neighborhood").HasMaxLength(OrderAddress.MaxNeighborhoodLength);
            address.Property(a => a.City).HasColumnName("city").HasMaxLength(ServedCity.MaxNameLength);
            address.Property(a => a.State).HasColumnName("state").HasMaxLength(2);
            address.Property(a => a.IbgeCode).HasColumnName("ibge_code");
        });

        order.Property(o => o.Description).HasMaxLength(Order.MaxDescriptionLength).IsRequired();

        order.ComplexProperty(o => o.Schedule, schedule =>
        {
            schedule.Property(s => s.Timing).HasColumnName("timing").HasConversion<string>().HasMaxLength(20);
            schedule.Property(s => s.Date).HasColumnName("wanted_date");
            schedule.Property(s => s.Period).HasColumnName("wanted_period").HasConversion<string>().HasMaxLength(20);
        });

        order.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        order.Property(o => o.CreatedAt);
        order.Property(o => o.CancelledAt);

        // "Meus pedidos" e a contagem dos abertos leem pela pessoa.
        order.HasIndex(o => new { o.ClientId, o.CreatedAt });

        // O painel do profissional procura os abertos pelo serviço.
        order.HasIndex(o => new { o.ServiceCode, o.CreatedAt }).HasFilter("status = 'Open'");
    }
}

internal sealed class OrderPhotoConfiguration : IEntityTypeConfiguration<OrderPhoto>
{
    public void Configure(EntityTypeBuilder<OrderPhoto> photo)
    {
        photo.ToTable("order_photos");
        photo.HasKey(p => new { p.OrderId, p.Position });
        photo.Property(p => p.OrderId).ValueGeneratedNever();
        photo.Property(p => p.Position).ValueGeneratedNever();
        photo.Property(p => p.StorageKey).HasMaxLength(200).IsRequired();
        photo.Property(p => p.SizeBytes);
        photo.HasOne<Order>().WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}
