using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

public class CqrsRegistrationTests
{
    [Fact]
    public void AddCqrs_RegistersTheDispatchers()
    {
        var services = new ServiceCollection();

        services.AddCqrs(typeof(Result).Assembly);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IQueryDispatcher>().Should().NotBeNull();
    }

    [Fact]
    public void AddCqrsFromTypes_RegistersEachHandlerUnderItsInterface()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Recorder>();

        services.AddCqrsFromTypes([typeof(CreateThingHandler), typeof(RenameThingHandler), typeof(GetThingNameHandler)]);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var resolver = scope.ServiceProvider;
        resolver.GetRequiredService<ICommandHandler<CreateThing, Guid>>().Should().BeOfType<CreateThingHandler>();
        resolver.GetRequiredService<ICommandHandler<RenameThing>>().Should().BeOfType<RenameThingHandler>();
        resolver.GetRequiredService<IQueryHandler<GetThingName, string>>().Should().BeOfType<GetThingNameHandler>();
    }

    [Fact]
    public void AddCqrsFromTypes_WithAHandlerForSeveralRequests_RegistersEachOne()
    {
        var services = new ServiceCollection();

        services.AddCqrsFromTypes([typeof(PingPongHandler)]);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ICommandHandler<PingCommand>>().Should().BeOfType<PingPongHandler>();
        scope.ServiceProvider.GetRequiredService<IQueryHandler<PongQuery, string>>().Should().BeOfType<PingPongHandler>();
    }

    [Fact]
    public void AddCqrsFromTypes_IgnoresTypesThatAreNotConcreteHandlers()
    {
        var services = new ServiceCollection();
        Type[] ignored = [typeof(AbstractCreateThingHandler), typeof(OpenGenericCreateThingHandler<>), typeof(Recorder)];

        services.AddCqrsFromTypes(ignored);

        services.Select(descriptor => descriptor.ImplementationType).Should().NotContain(ignored);
    }

    [Fact]
    public void AddCqrsFromTypes_WithTwoHandlersForTheSameRequest_Throws()
    {
        var services = new ServiceCollection();

        var act = () => services.AddCqrsFromTypes([typeof(CreateThingHandler), typeof(DuplicateCreateThingHandler)]);

        act.Should().Throw<InvalidOperationException>().WithMessage($"*{nameof(CreateThing)}*");
    }

    [Fact]
    public void AddCqrsFromTypes_CalledTwiceWithTheSameTypes_RegistersOnlyOnce()
    {
        var services = new ServiceCollection();
        Type[] handlers = [typeof(CreateThingHandler)];

        services.AddCqrsFromTypes(handlers);
        services.AddCqrsFromTypes(handlers);

        services.Count(descriptor => descriptor.ServiceType == typeof(ICommandDispatcher)).Should().Be(1);
        services.Count(descriptor => descriptor.ServiceType == typeof(IQueryDispatcher)).Should().Be(1);
        services.Count(descriptor => descriptor.ServiceType == typeof(ICommandHandler<CreateThing, Guid>)).Should().Be(1);
    }
}
