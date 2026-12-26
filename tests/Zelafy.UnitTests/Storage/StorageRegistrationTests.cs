using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Storage;
using Zelafy.Storage;

namespace Zelafy.UnitTests.Storage;

public class StorageRegistrationTests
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

    /// <summary>O armazenamento registrado sobre uma configuração em memória, como a API faz na partida.</summary>
    internal static ServiceProvider Build(Dictionary<string, string?> settings, string environment = "Dev")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment(environment));
        services.AddFileStorage(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
    }

    [Fact]
    public void WithoutAStorageConfigured_ThePhotosCannotBeKept()
    {
        using var provider = Build();

        provider.GetRequiredService<IFileStorage>().Should().BeOfType<UnconfiguredFileStorage>();
    }

    [Theory]
    [InlineData("Memory")]
    [InlineData("memory")]
    public void TheMemoryStorage_IsChosenByConfiguration_AndIsTheSameForTheWholeProcess(string value)
    {
        using var provider = Build(value);

        var first = provider.GetRequiredService<IFileStorage>();
        using var scope = provider.CreateScope();
        var inAScope = scope.ServiceProvider.GetRequiredService<IFileStorage>();

        first.Should().BeOfType<InMemoryFileStorage>();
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
    public void TheStorage_IsOneForTheProcess_AndIsRegisteredOnceEvenIfItIsAddedTwice()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddFileStorage(configuration);
        services.AddFileStorage(configuration);

        services.Where(descriptor => descriptor.ServiceType == typeof(IFileStorage))
            .Should().ContainSingle().Which.Lifetime.Should().Be(ServiceLifetime.Singleton);
        services.Where(descriptor => descriptor.ServiceType == typeof(IValidateOptions<FileStorageOptions>)).Should().ContainSingle();
    }

    [Fact]
    public void TheRegistration_RefusesNullArguments()
    {
        var withoutServices = () => StorageServiceCollectionExtensions.AddFileStorage(null!, new ConfigurationBuilder().Build());
        var withoutConfiguration = () => new ServiceCollection().AddFileStorage(null!);

        withoutServices.Should().Throw<ArgumentNullException>();
        withoutConfiguration.Should().Throw<ArgumentNullException>();
    }
}
