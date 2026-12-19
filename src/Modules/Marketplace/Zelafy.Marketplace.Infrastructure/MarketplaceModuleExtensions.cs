using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure.Data;
using Zelafy.Marketplace.Infrastructure.Notices;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Marketplace.Infrastructure;

public static class MarketplaceModuleExtensions
{
    /// <summary>
    /// Registra o módulo Marketplace inteiro: o que ele faz (comandos e consultas) e como guarda (banco e arquivos).
    /// Precisa da persistência registrada antes (<c>AddPersistence</c>) e do módulo Identity, de quem pede o papel de
    /// profissional, os nomes de quem se confere e o envio dos avisos. Uma configuração de armazenamento ou de avisos
    /// inválida derruba a partida.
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

        // Um só para o processo: as fotos guardadas na memória precisam sobreviver de um pedido para o outro, e o
        // cliente do S3 é feito para ser compartilhado.
        services.TryAddSingleton<InMemoryDocumentStorage>();
        services.TryAddSingleton<IDocumentStorage>(ChooseDocumentStorage);

        // A rotina que manda os avisos por SMS das decisões (liga e desliga em Marketplace:Notices:PollInterval).
        services.AddOptions<NoticeDispatchOptions>()
            .Bind(configuration.GetSection(NoticeDispatchOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<NoticeDispatchOptions>, NoticeDispatchOptionsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, VerificationNoticeWorker>());

        services.TryAddScoped<MarketplaceDb>();
        services.TryAddScoped<IProfessionalProfileRepository, ProfessionalProfileRepository>();
        services.TryAddScoped<IVerificationDocumentRepository, VerificationDocumentRepository>();
        services.TryAddScoped<IDiscardedDocumentRepository, DiscardedDocumentRepository>();
        services.TryAddScoped<IVerificationNoticeRepository, VerificationNoticeRepository>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleMigrator, MarketplaceMigrator>());

        return services;
    }

    private static IDocumentStorage ChooseDocumentStorage(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<DocumentStorageOptions>>().Value;

        if (DocumentStorageOptionsValidator.IsMemory(options.Storage))
        {
            return provider.GetRequiredService<InMemoryDocumentStorage>();
        }

        // O contêiner descarta o armazenamento (e o cliente do S3 dentro dele) quando a API para.
        return DocumentStorageOptionsValidator.IsS3(options.Storage)
            ? new S3DocumentStorage(S3ClientFactory.Create(options.S3), options.S3.BucketName)
            : new UnconfiguredDocumentStorage();
    }
}
