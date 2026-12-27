using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zelafy.Marketplace.Domain.Catalog;

namespace Zelafy.Marketplace.Infrastructure.Data.Configurations;

// O catálogo: categorias, serviços, perguntas e cidades. A chave de cada item é o código, que os perfis guardam e que não
// muda mais; as perguntas têm id próprio. As propriedades só com get precisam ser mapeadas à mão para o construtor.
internal sealed class ServiceCategoryConfiguration : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> category)
    {
        category.ToTable("service_categories");
        category.HasKey(c => c.Code);
        category.Property(c => c.Code).HasMaxLength(CatalogCodes.MaxLength).ValueGeneratedNever();
        category.Property(c => c.Name).HasMaxLength(ServiceCategory.MaxNameLength).IsRequired();
        category.Property(c => c.Description).HasMaxLength(ServiceCategory.MaxDescriptionLength).IsRequired();
        category.Property(c => c.Icon).HasMaxLength(CatalogIcons.MaxLength).IsRequired();
        category.Property(c => c.IsActive);
        category.Property(c => c.Position);
    }
}

internal sealed class CatalogServiceConfiguration : IEntityTypeConfiguration<CatalogService>
{
    public void Configure(EntityTypeBuilder<CatalogService> service)
    {
        service.ToTable("catalog_services");
        service.HasKey(s => s.Code);
        service.Property(s => s.Code).HasMaxLength(CatalogCodes.MaxLength).ValueGeneratedNever();
        service.Property(s => s.CategoryCode).HasMaxLength(CatalogCodes.MaxLength).IsRequired();
        service.Property(s => s.Name).HasMaxLength(CatalogService.MaxNameLength).IsRequired();
        service.Property(s => s.IsActive);
        service.Property(s => s.Position);
        service.HasOne<ServiceCategory>().WithMany().HasForeignKey(s => s.CategoryCode).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CatalogQuestionConfiguration : IEntityTypeConfiguration<CatalogQuestion>
{
    public void Configure(EntityTypeBuilder<CatalogQuestion> question)
    {
        question.ToTable("catalog_questions");
        question.HasKey(q => q.Id);
        question.Property(q => q.Id).ValueGeneratedNever();

        // Nulo: a pergunta é de todos os serviços.
        question.Property(q => q.ServiceCode).HasMaxLength(CatalogCodes.MaxLength);
        question.Property(q => q.Position);
        question.Property(q => q.Text).HasMaxLength(CatalogQuestion.MaxTextLength).IsRequired();
        question.Property(q => q.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
        question.Property(q => q.IsRequired);
        question.PrimitiveCollection(q => q.Options).HasField("_options");
        question.HasOne<CatalogService>().WithMany().HasForeignKey(q => q.ServiceCode).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ServedCityConfiguration : IEntityTypeConfiguration<ServedCity>
{
    public void Configure(EntityTypeBuilder<ServedCity> city)
    {
        city.ToTable("served_cities");
        city.HasKey(c => c.Code);
        city.Property(c => c.Code).HasMaxLength(CatalogCodes.MaxLength).ValueGeneratedNever();
        city.Property(c => c.IbgeCode);
        city.HasIndex(c => c.IbgeCode).IsUnique();
        city.Property(c => c.Name).HasMaxLength(ServedCity.MaxNameLength).IsRequired();
        city.Property(c => c.State).HasMaxLength(2).IsRequired();
        city.Property(c => c.IsActive);
        city.Property(c => c.Position);
    }
}
