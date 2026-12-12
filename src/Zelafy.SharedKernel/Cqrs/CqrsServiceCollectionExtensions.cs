using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zelafy.SharedKernel.Cqrs.Behaviors;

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
    /// Registra os despachantes, o pipeline (log e telemetria, validação e, nos comandos, transação, nessa ordem)
    /// e os handlers e validadores concretos encontrados nos assemblies informados.
    /// Dois handlers para o mesmo comando ou consulta derrubam a partida.
    /// O host precisa registrar o <c>ILogger&lt;&gt;</c> e o <see cref="Persistence.IAtomicWork"/>.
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
        services.TryAddSingleton(TimeProvider.System);
        AddBehaviors(services);

        foreach (var implementation in candidateTypes.Where(IsConcreteClass))
        {
            foreach (var service in implementation.GetInterfaces())
            {
                if (IsHandlerInterface(service))
                {
                    RegisterHandler(services, service, implementation);
                }
                else if (IsValidatorInterface(service))
                {
                    // Um escopo por requisição, como os handlers: um validador pode precisar de serviços de escopo.
                    services.TryAddEnumerable(ServiceDescriptor.Scoped(service, implementation));
                }
            }
        }

        return services;
    }

    // A ordem do registro é a ordem de execução, do mais externo ao mais interno. O log vem primeiro para
    // enxergar até a falha da validação e da transação. A transação exige IBaseCommand: o contêiner a ignora
    // para uma consulta. O cache das consultas entra com a primeira consulta que precisar dele.
    private static void AddBehaviors(IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>)));
    }

    private static bool IsConcreteClass(Type type)
        => type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false };

    private static bool IsHandlerInterface(Type type)
        => type.IsGenericType && HandlerInterfaces.Contains(type.GetGenericTypeDefinition());

    private static bool IsValidatorInterface(Type type)
        => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IValidator<>);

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
