using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Api.Endpoints;

namespace Zelafy.UnitTests.Api.Endpoints;

public class EndpointModuleExtensionsTests
{
    private static readonly Assembly ThisAssembly = typeof(EndpointModuleExtensionsTests).Assembly;

    [Fact]
    public void AddEndpointModules_RegistersEveryConcreteModuleAndNothingElse()
    {
        var services = new ServiceCollection();

        services.AddEndpointModules(ThisAssembly);

        ImplementationsOf(services).Should().BeEquivalentTo([typeof(FirstModule), typeof(SecondModule)]);
    }

    [Fact]
    public void AddEndpointModules_CalledTwice_DoesNotDuplicateAnything()
    {
        var services = new ServiceCollection();

        services.AddEndpointModules(ThisAssembly);
        services.AddEndpointModules(ThisAssembly);

        ImplementationsOf(services).Should().HaveCount(2);
    }

    [Fact]
    public void MapEndpointModules_MapsTheRoutesOfEveryModuleExactlyOnce()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddEndpointModules(ThisAssembly);
        builder.Services.AddEndpointModules(ThisAssembly);
        using var app = builder.Build();

        app.MapEndpointModules();

        var routes = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText);
        routes.Should().BeEquivalentTo(["/unit/first", "/unit/second"]);
    }

    [Fact]
    public void BothExtensions_RejectMissingArguments()
    {
        var services = new ServiceCollection();

        FluentActions.Invoking(() => EndpointModuleExtensions.AddEndpointModules(null!, ThisAssembly))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => services.AddEndpointModules(null!))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => EndpointModuleExtensions.MapEndpointModules(null!))
            .Should().Throw<ArgumentNullException>();
    }

    private static IEnumerable<Type?> ImplementationsOf(IServiceCollection services)
        => services.Where(descriptor => descriptor.ServiceType == typeof(IEndpointModule))
            .Select(descriptor => descriptor.ImplementationType);

    private sealed class FirstModule : IEndpointModule
    {
        public void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/unit/first", () => "first");
    }

    private sealed class SecondModule : IEndpointModule
    {
        public void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/unit/second", () => "second");
    }

    private abstract class AbstractModule : IEndpointModule
    {
        public void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/unit/abstract", () => "never");
    }

    private sealed class NotAModule
    {
        public void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/unit/not-a-module", () => "never");
    }
}
