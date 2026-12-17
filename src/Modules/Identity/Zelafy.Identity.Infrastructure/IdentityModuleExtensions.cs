using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Infrastructure.Data;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.Identity.Infrastructure.Security;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Security;

namespace Zelafy.Identity.Infrastructure;

public static class IdentityModuleExtensions
{
    /// <summary>
    /// Registra o módulo Identity inteiro: o que ele faz (comandos, consultas, regras do código e da sessão) e como
    /// faz (banco, tokens, remetente do código). Precisa da persistência registrada antes (<c>AddPersistence</c>).
    /// Toda configuração inválida ou ausente (chaves, seção do JWT) derruba a partida.
    /// </summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddIdentityApplication(configuration);
        services.AddJwtOptions(configuration);

        services.AddOptions<OtpInfrastructureOptions>()
            .Bind(configuration.GetSection(OtpOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<OtpInfrastructureOptions>, OtpInfrastructureOptionsValidator>());

        services.TryAddSingleton<IOtpCodes, HmacOtpCodes>();
        services.TryAddSingleton<IRefreshTokens, RandomRefreshTokens>();
        services.TryAddSingleton<IAccessTokens, JwtAccessTokens>();
        services.TryAddScoped<IOtpSender>(ChooseOtpSender);
        services.TryAddScoped<ITextSender>(ChooseTextSender);
        services.AddHttpClient(BrevoSmsClient.HttpClientName, client =>
        {
            client.BaseAddress = BrevoSmsClient.BaseAddress;

            // O prazo de cada envio é o da configuração (Identity:Otp:Brevo:Timeout), e quem o aplica é o remetente.
            client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
        });

        services.TryAddScoped<IdentityDb>();
        services.TryAddScoped<ILoginChallengeRepository, LoginChallengeRepository>();
        services.TryAddScoped<IUserRepository, UserRepository>();
        services.TryAddScoped<ISessionRepository, SessionRepository>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModuleMigrator, IdentityMigrator>());

        return services;
    }

    private static ITextSender ChooseTextSender(IServiceProvider provider)
    {
        var sender = provider.GetRequiredService<IOptions<OtpInfrastructureOptions>>().Value.Sender;

        if (OtpInfrastructureOptionsValidator.IsLogSender(sender))
        {
            return ActivatorUtilities.CreateInstance<LoggingTextSender>(provider);
        }

        return OtpInfrastructureOptionsValidator.IsBrevoSender(sender)
            ? ActivatorUtilities.CreateInstance<BrevoTextSender>(provider)
            : ActivatorUtilities.CreateInstance<UnavailableTextSender>(provider);
    }

    private static IOtpSender ChooseOtpSender(IServiceProvider provider)
    {
        var sender = provider.GetRequiredService<IOptions<OtpInfrastructureOptions>>().Value.Sender;

        if (OtpInfrastructureOptionsValidator.IsLogSender(sender))
        {
            return ActivatorUtilities.CreateInstance<LoggingOtpSender>(provider);
        }

        return OtpInfrastructureOptionsValidator.IsBrevoSender(sender)
            ? ActivatorUtilities.CreateInstance<BrevoOtpSender>(provider)
            : ActivatorUtilities.CreateInstance<UnavailableOtpSender>(provider);
    }
}
