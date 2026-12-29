using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application;

public static class MarketplaceApplicationExtensions
{
    /// <summary>
    /// Registra o que o módulo Marketplace faz: os handlers e os validadores. Quem guarda os dados é a infraestrutura.
    /// O papel de profissional, os nomes e os telefones e o aviso por SMS são pedidos ao Identity
    /// (<c>IUserRoleGrants</c>, <c>IUserDirectory</c>, <c>IUserContacts</c> e <c>IUserTextMessages</c>), que precisa estar registrado.
    /// </summary>
    public static IServiceCollection AddMarketplaceApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<HiringOptions>().Bind(configuration.GetSection(HiringOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<HiringOptions>, HiringOptionsValidator>());

        services.TryAddScoped<INoticeDispatcher, NoticeDispatcher>();
        services.TryAddScoped<HireSettlement>();
        services.TryAddScoped<HireReader>();

        return services.AddCqrs(typeof(MarketplaceApplicationExtensions).Assembly);
    }
}
