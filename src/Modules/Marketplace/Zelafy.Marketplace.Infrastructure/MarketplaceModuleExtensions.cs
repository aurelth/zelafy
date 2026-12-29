using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure.Cities;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.Marketplace.Infrastructure.Hires;
using Zelafy.Marketplace.Infrastructure.Notices;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure;

public static class MarketplaceModuleExtensions
{
    /// <summary>
    /// Registra o módulo Marketplace inteiro: o que ele faz (comandos e consultas) e como guarda no banco.
    /// Precisa da persistência (<c>AddPersistence</c>) e do armazenamento de arquivos (<c>AddFileStorage</c>), da procura de CEP (<c>AddPostalCodes</c>), dos pagamentos (<c>AddPayments</c>) e do módulo
    /// Identity, de quem pede o papel de profissional, os nomes de quem se confere e o envio dos avisos. Uma configuração
    /// de avisos inválida derruba a partida.
    /// </summary>
    public static IServiceCollection AddMarketplaceModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMarketplaceApplication(configuration);

        // A rotina que manda os avisos por SMS (liga e desliga em Marketplace:Notices:PollInterval).
        services.AddOptions<NoticeDispatchOptions>()
            .Bind(configuration.GetSection(NoticeDispatchOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<NoticeDispatchOptions>, NoticeDispatchOptionsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NoticeWorker>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, HireWorker>());

        services.TryAddScoped<MarketplaceDb>();
        services.TryAddScoped<IProfessionalProfileRepository, ProfessionalProfileRepository>();
        services.TryAddScoped<IVerificationDocumentRepository, VerificationDocumentRepository>();
        services.TryAddScoped<IDiscardedDocumentRepository, DiscardedDocumentRepository>();
        services.TryAddScoped<INoticeRepository, NoticeRepository>();
        services.TryAddScoped<ICatalogRepository, CatalogRepository>();
        services.TryAddScoped<IWaitingListRepository, WaitingListRepository>();
        services.TryAddScoped<IOrderRepository, OrderRepository>();
        services.TryAddScoped<IProposalRepository, ProposalRepository>();
        services.TryAddScoped<IHireRepository, HireRepository>();
        services.TryAddSingleton<IMunicipalityDirectory, IbgeMunicipalityDirectory>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleMigrator, MarketplaceMigrator>());

        return services;
    }
}
