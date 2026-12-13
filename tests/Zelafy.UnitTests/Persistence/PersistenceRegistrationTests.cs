using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Zelafy.Persistence;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.UnitTests.Persistence;

public class PersistenceRegistrationTests
{
    [Theory]
    [InlineData(typeof(IAtomicWork), ServiceLifetime.Scoped)]
    [InlineData(typeof(IDbSession), ServiceLifetime.Scoped)]
    [InlineData(typeof(IDatabaseProbe), ServiceLifetime.Singleton)]
    [InlineData(typeof(NpgsqlDataSource), ServiceLifetime.Singleton)]
    public void EachService_HasTheLifetimeItNeeds(Type service, ServiceLifetime lifetime)
    {
        var services = PersistenceSetup.Services(PersistenceSetup.ValidConnectionString);

        services.Should().ContainSingle(descriptor => descriptor.ServiceType == service)
            .Which.Lifetime.Should().Be(lifetime);
    }

    [Fact]
    public void InAScope_TheAtomicWorkAndTheSessionAreTheSameInstance()
    {
        using var provider = PersistenceSetup.Provider(PersistenceSetup.Services(PersistenceSetup.UnreachableConnectionString));
        using var scope = provider.CreateScope();

        var atomicWork = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
        var session = scope.ServiceProvider.GetRequiredService<IDbSession>();

        session.Should().BeSameAs(atomicWork);
    }

    [Fact]
    public void EachScope_GetsItsOwnTransaction()
    {
        using var provider = PersistenceSetup.Provider(PersistenceSetup.Services(PersistenceSetup.UnreachableConnectionString));
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        first.ServiceProvider.GetRequiredService<IAtomicWork>()
            .Should().NotBeSameAs(second.ServiceProvider.GetRequiredService<IAtomicWork>());
    }

    [Fact]
    public void ThePoolAndTheProbe_AreSharedByTheWholeProcess()
    {
        using var provider = PersistenceSetup.Provider(PersistenceSetup.Services(PersistenceSetup.UnreachableConnectionString));
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        first.ServiceProvider.GetRequiredService<IDatabaseProbe>()
            .Should().BeSameAs(second.ServiceProvider.GetRequiredService<IDatabaseProbe>());
        first.ServiceProvider.GetRequiredService<NpgsqlDataSource>()
            .Should().BeSameAs(second.ServiceProvider.GetRequiredService<NpgsqlDataSource>());
    }

    [Fact]
    public void ResolvingTheServices_NeverConnectsToTheDatabase()
    {
        // O banco não existe: se resolver conectasse, isto lançaria.
        using var provider = PersistenceSetup.Provider(PersistenceSetup.Services(PersistenceSetup.UnreachableConnectionString));
        using var scope = provider.CreateScope();

        var act = () =>
        {
            scope.ServiceProvider.GetRequiredService<IAtomicWork>();
            scope.ServiceProvider.GetRequiredService<IDbSession>();
            scope.ServiceProvider.GetRequiredService<IDatabaseProbe>();
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void RegisteringTwice_DoesNotDuplicateAnyService()
    {
        var services = PersistenceSetup.Services(PersistenceSetup.ValidConnectionString);

        services.AddPersistence(PersistenceSetup.Configuration(PersistenceSetup.ValidConnectionString));

        Type[] registered = [typeof(IAtomicWork), typeof(IDbSession), typeof(IDatabaseProbe), typeof(NpgsqlDataSource)];
        foreach (var service in registered)
        {
            services.Should().ContainSingle(descriptor => descriptor.ServiceType == service, because: service.Name);
        }

        services.Where(descriptor => descriptor.ServiceType == typeof(IValidateOptions<PostgresOptions>))
            .Should().ContainSingle("duas validações da mesma configuração só repetiriam as mensagens");
    }

    [Fact]
    public void AHostThatRegisteredItsOwnAtomicWork_KeepsIt()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IAtomicWork, OtherAtomicWork>();
        services.AddPersistence(PersistenceSetup.Configuration(PersistenceSetup.UnreachableConnectionString));
        using var provider = PersistenceSetup.Provider(services);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IAtomicWork>().Should().BeOfType<OtherAtomicWork>();
        scope.ServiceProvider.GetRequiredService<IDbSession>().Should().NotBeOfType<OtherAtomicWork>();
    }

    [Fact]
    public void ANullArgument_IsRefusedWithItsName()
    {
        var services = new ServiceCollection();

        var nullServices = () => PersistenceServiceCollectionExtensions.AddPersistence(null!, new ConfigurationBuilder().Build());
        var nullConfiguration = () => services.AddPersistence(null!);

        nullServices.Should().Throw<ArgumentNullException>().WithParameterName("services");
        nullConfiguration.Should().Throw<ArgumentNullException>().WithParameterName("configuration");
    }

    private sealed class OtherAtomicWork : IAtomicWork
    {
        public Task Begin(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task Commit(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task Rollback(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
