using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.Api.Http;

namespace Zelafy.Api.Hosting;

internal static class RateLimitingExtensions
{
    // Um pedido a cada milissegundo é o mais rápido que um balde repõe fichas (a validação já proíbe configurações piores).
    private static readonly TimeSpan MinimumReplenishmentPeriod = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// Limita os pedidos por endereço (o IP real, depois do <c>UseForwardedHeaders</c>), com um balde de fichas por
    /// endereço e por política: o balde começa cheio (<c>PermitLimit</c> pedidos de uma vez), cada pedido gasta uma
    /// ficha e as fichas voltam num ritmo constante, de modo que o balde se recompõe por inteiro em <c>Window</c>.
    /// Quem passa do limite recebe, no <c>Retry-After</c>, o tempo até a próxima ficha (a janela deslizante do .NET
    /// não informa esse tempo, e a tela precisa dele). Os baldes vivem na memória do processo: reiniciar a API os
    /// zera e, com mais de uma instância, cada uma conta os seus. Para uma instância só, que é o desenho de hoje, é exato.
    /// </summary>
    public static IServiceCollection AddZelafyRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<RateLimitingOptions>, RateLimitingOptionsValidator>());

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = RateLimitRejection.WriteAsync;
            limiter.AddPolicy(RateLimitPolicies.AuthCode, context => PartitionOf(context, rules => rules.AuthCode));
            limiter.AddPolicy(RateLimitPolicies.AuthVerify, context => PartitionOf(context, rules => rules.AuthVerify));
            limiter.AddPolicy(RateLimitPolicies.AuthGeneral, context => PartitionOf(context, rules => rules.AuthGeneral));
            limiter.AddPolicy(RateLimitPolicies.DocumentUpload, context => PartitionOf(context, rules => rules.DocumentUpload));
            limiter.AddPolicy(RateLimitPolicies.PostalCode, context => PartitionOf(context, rules => rules.PostalCode));
            limiter.AddPolicy(RateLimitPolicies.OrderSubmit, context => PartitionOf(context, rules => rules.OrderSubmit));
        });

        return services;
    }

    /// <summary>De quanto em quanto tempo volta uma ficha, para o balde cheio se recompor em <c>Window</c>.</summary>
    internal static TimeSpan ReplenishmentPeriod(RateLimitRule rule)
        => TimeSpan.FromTicks(Math.Max(rule.Window.Ticks / rule.PermitLimit, MinimumReplenishmentPeriod.Ticks));

    private static RateLimitPartition<string> PartitionOf(HttpContext context, Func<RateLimitingOptions, RateLimitRule> select)
    {
        // As opções são lidas a cada pedido (e já foram validadas na partida): o limitador só é criado na primeira vez de cada endereço.
        var rule = select(context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value);

        return RateLimitPartition.GetTokenBucketLimiter(
            ClientAddress.KeyOf(context.Connection.RemoteIpAddress),
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = rule.PermitLimit,
                TokensPerPeriod = 1,
                ReplenishmentPeriod = ReplenishmentPeriod(rule),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
    }
}
