using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application;

public static class MarketplaceApplicationExtensions
{
    /// <summary>
    /// Registra o que o módulo Marketplace faz: os handlers e os validadores. Quem guarda os dados é a infraestrutura.
    /// O papel de profissional é pedido ao Identity (<c>IUserRoleGrants</c>), que precisa estar registrado.
    /// </summary>
    public static IServiceCollection AddMarketplaceApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddCqrs(typeof(MarketplaceApplicationExtensions).Assembly);
    }
}
