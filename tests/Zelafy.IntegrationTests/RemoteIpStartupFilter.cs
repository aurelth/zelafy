using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Zelafy.IntegrationTests;

/// <summary>
/// O servidor de teste não tem conexão de rede, então a API não vê um endereço de origem. Este filtro, que só existe
/// nos testes, deixa cada pedido dizer "venho deste endereço" no cabeçalho <see cref="Header"/>, para os testes
/// reproduzirem clientes, proxies de confiança e proxies desconhecidos.
/// </summary>
internal sealed class RemoteIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Remote-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        return app =>
        {
            app.Use(async (context, pipeline) =>
            {
                if (context.Request.Headers.TryGetValue(Header, out var value) && IPAddress.TryParse(value.ToString(), out var address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                await pipeline();
            });

            next(app);
        };
    }
}
