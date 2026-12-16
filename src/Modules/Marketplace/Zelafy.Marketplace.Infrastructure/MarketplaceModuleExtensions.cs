using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure;

public static class MarketplaceModuleExtensions
{
    /// <summary>
    /// Registra o módulo Marketplace inteiro: o que ele faz (comandos e consultas) e como guarda (banco). Precisa da
    /// persistência registrada antes (<c>AddPersistence</c>) e do módulo Identity, de quem pede o papel de profissional.
    /// </summary>
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddMarketplaceApplication();

        services.TryAddScoped<MarketplaceDb>();
        services.TryAddScoped<IProfessionalProfileRepository, ProfessionalProfileRepository>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleMigrator, MarketplaceMigrator>());

        return services;
    }
}
