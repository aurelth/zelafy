using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Contracts;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Identity.Application;

public static class IdentityApplicationExtensions
{
    /// <summary>
    /// Registra o que o módulo Identity faz: as regras do código e da sessão (configuração validada na partida),
    /// os handlers e os validadores. Quem entrega o código, guarda os dados e assina os tokens é a infraestrutura.
    /// </summary>
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<OtpOptions>().Bind(configuration.GetSection(OtpOptions.SectionName)).ValidateOnStart();
        services.AddOptions<SessionOptions>().Bind(configuration.GetSection(SessionOptions.SectionName)).ValidateOnStart();
        services.AddOptions<TermsOptions>().Bind(configuration.GetSection(TermsOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OtpOptions>, OtpOptionsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SessionOptions>, SessionOptionsValidator>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<TermsOptions>, TermsOptionsValidator>());

        services.TryAddScoped<SessionIssuer>();
        services.TryAddScoped<LoginSessions>();
        services.TryAddScoped<ProfilePhotoRemoval>();
        services.TryAddScoped<IUserRoleGrants, UserRoleGrants>();
        services.TryAddScoped<IUserDirectory, UserDirectory>();
        services.TryAddScoped<IUserContacts, UserContacts>();
        services.TryAddScoped<IUserTextMessages, UserTextMessages>();

        return services.AddCqrs(typeof(IdentityApplicationExtensions).Assembly);
    }
}
