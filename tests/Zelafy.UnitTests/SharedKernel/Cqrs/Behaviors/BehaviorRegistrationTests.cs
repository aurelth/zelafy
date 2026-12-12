using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Cqrs.Behaviors;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

public class BehaviorRegistrationTests
{
    private static readonly Type[] CommandBehaviors =
    [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(TransactionBehavior<,>),
    ];

    [Fact]
    public void AddCqrs_RegistersTheThreeBehaviorsInTheirOrder()
    {
        var services = new ServiceCollection();

        services.AddCqrsFromTypes(PipelineSamples.Types);

        BehaviorTypes(services).Should().Equal(CommandBehaviors);
    }

    [Fact]
    public void AddCqrs_CalledTwice_DoesNotDuplicateTheBehaviors()
    {
        var services = new ServiceCollection();

        services.AddCqrsFromTypes(PipelineSamples.Types);
        services.AddCqrsFromTypes(PipelineSamples.Types);

        BehaviorTypes(services).Should().HaveCount(3);
    }

    [Fact]
    public void ACommand_GetsLoggingValidationAndTransaction_InThatOrder()
    {
        BehaviorsOf<ProbeCommand, Result>().Should().Equal(CommandBehaviors);
    }

    [Fact]
    public void ACommandWithAResponse_GetsTheSameThreeBehaviors()
    {
        BehaviorsOf<RegisterPerson, Result<Guid>>().Should().Equal(CommandBehaviors);
    }

    [Fact]
    public void AQuery_NeverGetsTheTransaction()
    {
        BehaviorsOf<ProbeQuery, Result<int>>().Should().Equal(typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>));
    }

    [Fact]
    public void AddCqrsFromTypes_RegistersTheValidatorsOfEachRequest()
    {
        using var scope = CreateScope();

        var validators = scope.ServiceProvider.GetServices<IValidator<RegisterPerson>>();

        validators.Select(validator => validator.GetType()).Should().BeEquivalentTo(
            [typeof(RegisterPersonNameValidator), typeof(RegisterPersonSecretValidator)]);
    }

    [Fact]
    public void AddCqrsFromTypes_RegistersTheValidatorsAsScoped()
    {
        var services = new ServiceCollection();

        services.AddCqrsFromTypes(PipelineSamples.Types);

        var validators = services.Where(descriptor => descriptor.ServiceType == typeof(IValidator<RegisterPerson>)).ToList();
        validators.Should().HaveCount(2, "o teste não pode passar no vazio");
        validators.Should().OnlyContain(descriptor => descriptor.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void AddCqrsFromTypes_CalledTwice_DoesNotDuplicateTheValidators()
    {
        var services = new ServiceCollection();

        services.AddCqrsFromTypes(PipelineSamples.Types);
        services.AddCqrsFromTypes(PipelineSamples.Types);

        services.Count(descriptor => descriptor.ServiceType == typeof(IValidator<RegisterPerson>)).Should().Be(2);
    }

    [Fact]
    public void AddCqrs_RegistersTheSystemClockWhenNoneWasRegistered()
    {
        using var scope = CreateScope();

        scope.ServiceProvider.GetRequiredService<TimeProvider>().Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void AddCqrs_KeepsAClockRegisteredBeforehand()
    {
        var clock = new ManualTimeProvider();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(clock);

        services.AddCqrsFromTypes(PipelineSamples.Types);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TimeProvider>().Should().BeSameAs(clock);
    }

    private static IEnumerable<Type?> BehaviorTypes(IServiceCollection services)
        => services.Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType);

    // Os comportamentos que o contêiner entrega para um pedido, na ordem em que o pipeline os executa.
    private static List<Type> BehaviorsOf<TRequest, TResult>()
        where TResult : IResult<TResult>
    {
        using var scope = CreateScope();
        return scope.ServiceProvider.GetServices<IPipelineBehavior<TRequest, TResult>>()
            .Select(behavior => behavior.GetType().GetGenericTypeDefinition())
            .ToList();
    }

    private static IServiceScope CreateScope()
    {
        var services = new ServiceCollection();
        services.AddPipelineDoubles();
        services.AddCqrsFromTypes(PipelineSamples.Types);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new OwningScope(provider);
    }

    // Descarta o provedor junto com o escopo, para o teste não vazar o contêiner.
    private sealed class OwningScope : IServiceScope
    {
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        public OwningScope(ServiceProvider provider)
        {
            _provider = provider;
            _scope = provider.CreateScope();
        }

        public IServiceProvider ServiceProvider => _scope.ServiceProvider;

        public void Dispose()
        {
            _scope.Dispose();
            _provider.Dispose();
        }
    }
}
