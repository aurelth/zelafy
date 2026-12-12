using System.Reflection;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.ArchTests;

/// <summary>
/// Regras de CQRS escritas uma vez e reaproveitadas: valem para a solução inteira
/// e, com <c>inNamespace</c>, para os tipos de exemplo que provam que a regra detecta a violação.
/// </summary>
internal static class CqrsRules
{
    // O lado de escrita: quem trata consultas não pode despachar comandos, chamar handlers de comando nem abrir transação.
    private static readonly string[] CommandSide =
    [
        typeof(ICommandDispatcher).FullName!,
        typeof(ICommandHandler<>).FullName!,
        typeof(ICommandHandler<,>).FullName!,
        typeof(IAtomicWork).FullName!,
    ];

    public static TestResult QueryHandlersDoNotDependOnTheCommandSide(
        IEnumerable<Assembly> assemblies,
        string? inNamespace = null)
    {
        var types = Types.InAssemblies(assemblies);

        var queryHandlers = inNamespace is null
            ? types.That().ImplementInterface(typeof(IQueryHandler<,>))
            : types.That().ResideInNamespace(inNamespace).And().ImplementInterface(typeof(IQueryHandler<,>));

        return queryHandlers.ShouldNot().HaveDependencyOnAny(CommandSide).GetResult();
    }

    public static IEnumerable<Type> QueryHandlers(IEnumerable<Assembly> assemblies, string inNamespace)
        => Types.InAssemblies(assemblies)
            .That().ResideInNamespace(inNamespace).And().ImplementInterface(typeof(IQueryHandler<,>))
            .GetTypes();
}
