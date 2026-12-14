using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

// A API usa o tipo novo do .NET; o do namespace HttpOverrides é o antigo, só dos membros obsoletos.
using IPNetwork = System.Net.IPNetwork;

namespace Zelafy.Api.Hosting;

/// <summary>
/// Como a API descobre o IP real de quem chama. Atrás de proxies, o endereço da conexão é o do último proxy; o do
/// cliente vem no cabeçalho <c>X-Forwarded-For</c>, e só se pode acreditar nele quando quem o escreveu é um proxy
/// nosso. Por isso são duas informações: quantos proxies existem na frente (<see cref="ForwardLimit"/>) e em quais
/// redes eles estão (<see cref="TrustedNetworks"/>). Valem as da seção <c>Http:ForwardedHeaders</c>, por variável de
/// ambiente (<c>Http__ForwardedHeaders__ForwardLimit</c>); o padrão é o de rodar sem proxy nenhum.
/// </summary>
internal sealed class ForwardedHeadersSettings
{
    public const string SectionName = "Http:ForwardedHeaders";

    public const int MaximumForwardLimit = 5;

    /// <summary>
    /// Quantos proxies de confiança existem entre o cliente e a API. Tem de ser igual ao desenho real: com um
    /// valor menor, a API toma o IP de um proxy pelo do cliente e todos viram o mesmo cliente; com um maior, um
    /// cliente de má-fé escolheria o IP que a API enxerga.
    /// </summary>
    public int ForwardLimit { get; set; } = 1;

    /// <summary>
    /// As redes (CIDR) dos proxies em que a API confia, além do loopback, que sempre vale. Um pedido que não vem
    /// de uma delas tem o <c>X-Forwarded-For</c> ignorado.
    /// </summary>
    public List<string> TrustedNetworks { get; set; } = [];
}

internal sealed class ForwardedHeadersSettingsValidator : IValidateOptions<ForwardedHeadersSettings>
{
    public ValidateOptionsResult Validate(string? name, ForwardedHeadersSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (options.ForwardLimit is < 1 or > ForwardedHeadersSettings.MaximumForwardLimit)
        {
            failures.Add($"{ForwardedHeadersSettings.SectionName}:ForwardLimit deve ficar entre 1 e {ForwardedHeadersSettings.MaximumForwardLimit}.");
        }

        for (var index = 0; index < options.TrustedNetworks.Count; index++)
        {
            var key = $"{ForwardedHeadersSettings.SectionName}:TrustedNetworks:{index}";
            if (!IPNetwork.TryParse(options.TrustedNetworks[index], out var network))
            {
                failures.Add($"{key} não é uma rede em notação CIDR (por exemplo, 172.16.0.0/12).");
            }
            else if (network.PrefixLength == 0)
            {
                // /0 é a internet inteira: qualquer pessoa passaria a escolher o IP que a API enxerga.
                failures.Add($"{key} não pode ser /0: confiar na internet inteira deixa qualquer um forjar o IP.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

internal static class ForwardedHeadersExtensions
{
    public static IServiceCollection AddZelafyForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ForwardedHeadersSettings>()
            .Bind(configuration.GetSection(ForwardedHeadersSettings.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ForwardedHeadersSettings>, ForwardedHeadersSettingsValidator>());

        // Só o IP do cliente: o esquema e o host do pedido continuam os da conexão com a API.
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersSettings>>((options, settings) =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
                options.ForwardLimit = settings.Value.ForwardLimit;

                foreach (var network in settings.Value.TrustedNetworks)
                {
                    options.KnownIPNetworks.Add(IPNetwork.Parse(network));
                }
            });

        return services;
    }
}
