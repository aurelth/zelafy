using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.UnitTests.Marketplace;

public class MarketplaceModuleRegistrationTests
{
    [Fact]
    public void TheRepositories_AreScoped()
    {
        var services = new ServiceCollection();
        services.AddMarketplaceModule(new ConfigurationBuilder().Build());

        ServiceLifetime LifetimeOf<T>() => services.Single(descriptor => descriptor.ServiceType == typeof(T)).Lifetime;

        LifetimeOf<IProfessionalProfileRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IVerificationDocumentRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IDiscardedDocumentRepository>().Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void TheModuleMigrator_IsRegisteredOnceEvenIfTheModuleIsAddedTwice()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddMarketplaceModule(configuration);
        services.AddMarketplaceModule(configuration);

        services.Where(descriptor => descriptor.ServiceType == typeof(IModuleMigrator)).Should().ContainSingle();
    }

    [Fact]
    public void TheModule_RefusesNullArguments()
    {
        var withoutServices = () => MarketplaceModuleExtensions.AddMarketplaceModule(null!, new ConfigurationBuilder().Build());
        var withoutConfiguration = () => new ServiceCollection().AddMarketplaceModule(null!);

        withoutServices.Should().Throw<ArgumentNullException>();
        withoutConfiguration.Should().Throw<ArgumentNullException>();
    }
}
