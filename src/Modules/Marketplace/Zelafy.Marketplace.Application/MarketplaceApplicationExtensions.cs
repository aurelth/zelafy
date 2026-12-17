using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Marketplace.Application;

public static class MarketplaceApplicationExtensions
{
    /// <summary>
    /// Registra o que o módulo Marketplace faz: os handlers e os validadores. Quem guarda os dados é a infraestrutura.
    /// O papel de profissional, os nomes de quem se confere e o aviso por SMS são pedidos ao Identity
    /// (<c>IUserRoleGrants</c>, <c>IUserDirectory</c> e <c>IUserTextMessages</c>), que precisa estar registrado.
    /// </summary>
    public static IServiceCollection AddMarketplaceApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IVerificationNoticeDispatcher, VerificationNoticeDispatcher>();

        return services.AddCqrs(typeof(MarketplaceApplicationExtensions).Assembly);
    }
}
