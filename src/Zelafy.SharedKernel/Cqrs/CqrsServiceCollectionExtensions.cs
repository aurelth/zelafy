using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Zelafy.SharedKernel.Cqrs;

public static class CqrsServiceCollectionExtensions
{
    private static readonly Type[] HandlerInterfaces =
    [
        typeof(ICommandHandler<>),
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>),
    ];

    /// <summary>
    /// Registra os despachantes e todos os handlers concretos encontrados nos assemblies informados.
    /// Dois handlers para o mesmo comando ou consulta derrubam a partida.
    /// </summary>
    public static IServiceCollection AddCqrs(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assemblies);

        return services.AddCqrsFromTypes(assemblies.SelectMany(assembly => assembly.GetTypes()));
    }

    // Separado do AddCqrs para os testes registrarem só os tipos que querem, sem varrer um assembly inteiro.
    internal static IServiceCollection AddCqrsFromTypes(
        this IServiceCollection services,
        IEnumerable<Type> candidateTypes)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(candidateTypes);

        services.TryAddScoped<ICommandDispatcher, CommandDispatcher>();
        services.TryAddScoped<IQueryDispatcher, QueryDispatcher>();

        foreach (var implementation in candidateTypes.Where(IsConcreteClass))
        {
            foreach (var service in implementation.GetInterfaces().Where(IsHandlerInterface))
            {
                RegisterHandler(services, service, implementation);
            }
        }

        return services;
    }

    private static bool IsConcreteClass(Type type)
        => type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false };

    private static bool IsHandlerInterface(Type type)
        => type.IsGenericType && HandlerInterfaces.Contains(type.GetGenericTypeDefinition());

    private static void RegisterHandler(IServiceCollection services, Type service, Type implementation)
    {
        var existing = services.FirstOrDefault(descriptor => descriptor.ServiceType == service);

        if (existing is null)
        {
            services.AddScoped(service, implementation);
            return;
        }

        // Registrar o mesmo handler duas vezes (por exemplo, AddCqrs chamado duas vezes) não muda nada.
        if (existing.ImplementationType == implementation)
        {
            return;
        }

        throw new InvalidOperationException(
            $"'{service.GetGenericArguments()[0].FullName}' tem mais de um handler: "
            + $"'{existing.ImplementationType?.FullName ?? "outro registro"}' e '{implementation.FullName}'. "
            + "Cada comando ou consulta tem exatamente um handler.");
    }
}
