using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zelafy.SharedKernel.PostalCodes;

namespace Zelafy.PostalCodes;

public static class PostalCodeServiceCollectionExtensions
{
    /// <summary>
    /// Registra a procura de endereço pelo CEP (<see cref="IPostalCodeDirectory"/>): BrasilAPI, com o ViaCEP de reserva.
    /// Os dois são públicos e sem chave: não há o que configurar.
    /// </summary>
    public static IServiceCollection AddPostalCodes(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient(HttpPostalCodeDirectory.HttpClientName, client =>
            {
                // A BrasilAPI pede que quem a usa se identifique.
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Zelafy/1.0 (+https://zelafy.com)");
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

                // O prazo é de cada consulta e quem o aplica é a própria procura.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            // O log padrão do cliente HTTP escreve o endereço de cada pedido, e nele vai o CEP.
            .RemoveAllLoggers();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IPostalCodeDirectory, HttpPostalCodeDirectory>();

        return services;
    }
}
