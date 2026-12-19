using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.UnitTests.Marketplace;

internal sealed class FakeHostEnvironment(string name) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = name;

    public string ApplicationName { get; set; } = "Zelafy.Tests";

    public string ContentRootPath { get; set; } = string.Empty;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

public class MarketplaceModuleRegistrationTests
{
    private static ServiceProvider Build(string? storage = null, string environment = "Dev")
    {
        Dictionary<string, string?> settings = [];
        if (storage is not null)
        {
            settings["Marketplace:Documents:Storage"] = storage;
        }

        return Build(settings, environment);
    }

    /// <summary>O módulo registrado sobre uma configuração em memória, como a API faz na partida.</summary>
    internal static ServiceProvider Build(Dictionary<string, string?> settings, string environment = "Dev")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment(environment));
        services.AddMarketplaceModule(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
    }

    [Fact]
    public void WithoutAStorageConfigured_ThePhotosCannotBeKept()
    {
        using var provider = Build();

        provider.GetRequiredService<IDocumentStorage>().Should().BeOfType<UnconfiguredDocumentStorage>();
    }

    [Theory]
    [InlineData("Memory")]
    [InlineData("memory")]
    public void TheMemoryStorage_IsChosenByConfiguration_AndIsTheSameForTheWholeProcess(string value)
    {
        using var provider = Build(value);

        var first = provider.GetRequiredService<IDocumentStorage>();
        using var scope = provider.CreateScope();
        var inAScope = scope.ServiceProvider.GetRequiredService<IDocumentStorage>();

        first.Should().BeOfType<InMemoryDocumentStorage>();
        inAScope.Should().BeSameAs(first, "as fotos guardadas na memória precisam sobreviver de um pedido para o outro");
    }

    [Fact]
    public void TheMemoryStorageInProduction_FailsTheStartupValidation()
    {
        using var provider = Build("Memory", environment: "Production");

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle().Which.Should().Contain("produção");
    }

    [Fact]
    public void AnUnknownStorage_FailsTheStartupValidation()
    {
        using var provider = Build("Disk");

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void WithTheStorageLeftEmptyInProduction_TheStartupValidationPasses()
    {
        using var provider = Build(environment: "Production");

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void TheRepositories_AreScoped_AndTheStorageIsOneForTheProcess()
    {
        var services = new ServiceCollection();
        services.AddMarketplaceModule(new ConfigurationBuilder().Build());

        ServiceLifetime LifetimeOf<T>() => services.Single(descriptor => descriptor.ServiceType == typeof(T)).Lifetime;

        LifetimeOf<IProfessionalProfileRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IVerificationDocumentRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IDiscardedDocumentRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IDocumentStorage>().Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void TheModuleMigrator_IsRegisteredOnceEvenIfTheModuleIsAddedTwice()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddMarketplaceModule(configuration);
        services.AddMarketplaceModule(configuration);

        services.Where(descriptor => descriptor.ServiceType == typeof(IModuleMigrator)).Should().ContainSingle();
        services.Where(descriptor => descriptor.ServiceType == typeof(IValidateOptions<DocumentStorageOptions>)).Should().ContainSingle();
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
