using System.Reflection;

namespace Zelafy.Api.Endpoints;

internal static class EndpointModuleExtensions
{
    public static IServiceCollection AddEndpointModules(this IServiceCollection services, Assembly assembly)
        => throw new NotImplementedException();

    public static IEndpointRouteBuilder MapEndpointModules(this IEndpointRouteBuilder endpoints)
        => throw new NotImplementedException();
}
