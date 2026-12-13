using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Zelafy.Api.Endpoints;

internal static class EndpointModuleExtensions
{
    /// <summary>Registra todo <see cref="IEndpointModule"/> concreto do assembly (registrar duas vezes não duplica).</summary>
    public static IServiceCollection AddEndpointModules(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var modules = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IEndpointModule)));

        foreach (var module in modules)
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IEndpointModule), module));
        }

        return services;
    }

    public static IEndpointRouteBuilder MapEndpointModules(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        foreach (var module in endpoints.ServiceProvider.GetServices<IEndpointModule>())
        {
            module.Map(endpoints);
        }

        return endpoints;
    }
}
