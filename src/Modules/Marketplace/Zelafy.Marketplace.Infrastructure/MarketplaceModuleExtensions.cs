using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure;

public static class MarketplaceModuleExtensions
{
    /// <summary>
    /// Registra o módulo Marketplace inteiro: o que ele faz (comandos e consultas) e como guarda (banco e arquivos).
    /// Precisa da persistência registrada antes (<c>AddPersistence</c>) e do módulo Identity, de quem pede o papel de
    /// profissional. Uma configuração de armazenamento inválida derruba a partida.
    /// </summary>
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMarketplaceApplication();

        services.AddOptions<DocumentStorageOptions>()
            .Bind(configuration.GetSection(DocumentStorageOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<DocumentStorageOptions>, DocumentStorageOptionsValidator>());

        // Um só para o processo: as fotos guardadas na memória precisam sobreviver de um pedido para o outro.
        services.TryAddSingleton<InMemoryDocumentStorage>();
        services.TryAddSingleton<IDocumentStorage>(ChooseDocumentStorage);

        services.TryAddScoped<MarketplaceDb>();
        services.TryAddScoped<IProfessionalProfileRepository, ProfessionalProfileRepository>();
        services.TryAddScoped<IVerificationDocumentRepository, VerificationDocumentRepository>();
        services.TryAddScoped<IDiscardedDocumentRepository, DiscardedDocumentRepository>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleMigrator, MarketplaceMigrator>());

        return services;
    }

    private static IDocumentStorage ChooseDocumentStorage(IServiceProvider provider)
        => DocumentStorageOptionsValidator.IsMemory(provider.GetRequiredService<IOptions<DocumentStorageOptions>>().Value.Storage)
            ? provider.GetRequiredService<InMemoryDocumentStorage>()
            : new UnconfiguredDocumentStorage();
}
