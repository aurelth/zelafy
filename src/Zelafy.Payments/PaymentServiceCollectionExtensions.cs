using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.Payments;

public static class PaymentServiceCollectionExtensions
{
    /// <summary>
    /// Registra quem recebe os pagamentos (<see cref="IPaymentGateway"/>): o provedor de mentira ou nenhum, conforme a
    /// configuração, que é validada na partida.
    /// </summary>
    public static IServiceCollection AddPayments(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<PaymentOptions>().Bind(configuration.GetSection(PaymentOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PaymentOptions>, PaymentOptionsValidator>());

        // Um só para o processo: as cobranças de mentira moram na memória.
        services.TryAddSingleton<IPaymentGateway>(provider
            => PaymentOptionsValidator.IsSimulated(provider.GetRequiredService<IOptions<PaymentOptions>>().Value.Provider)
                ? new SimulatedPaymentGateway()
                : new NoPaymentGateway());

        return services;
    }
}
