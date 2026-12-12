using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Zelafy.SharedKernel.Cqrs;

public static class CqrsServiceCollectionExtensions
{
    /// <summary>
    /// Registra os despachantes e todos os handlers concretos encontrados nos assemblies informados.
    /// Dois handlers para o mesmo comando ou consulta derrubam a partida.
    /// </summary>
    public static IServiceCollection AddCqrs(this IServiceCollection services, params Assembly[] assemblies)
        => throw new NotImplementedException();

    internal static IServiceCollection AddCqrsFromTypes(
        this IServiceCollection services,
        IEnumerable<Type> candidateTypes)
        => throw new NotImplementedException();
}
