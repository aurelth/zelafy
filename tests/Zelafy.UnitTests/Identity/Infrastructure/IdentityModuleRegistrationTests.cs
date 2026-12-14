using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Infrastructure;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.Identity.Infrastructure;

public class IdentityModuleRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings, bool withDefaultKeys = true)
    {
        if (withDefaultKeys)
        {
            settings.TryAdd("Jwt:SigningKey", TestKeys.JwtSigningKey);
            settings.TryAdd("Identity:Otp:HashKey", TestKeys.OtpHashKey);
            settings.TryAdd("Identity:Terms:Version", "teste-1");
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(settings.GetValueOrDefault("env") ?? "Staging"));
        services.AddIdentityModule(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
    }

    private static IOtpSender SenderOf(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOtpSender>();
    }

    [Fact]
    public void WithoutASenderConfigured_TheCodeCannotBeSent()
    {
        using var provider = Build([]);

        SenderOf(provider).Should().BeOfType<UnavailableOtpSender>();
    }

    [Theory]
    [InlineData("Log")]
    [InlineData("log")]
    public void TheLogSender_IsChosenByConfiguration(string value)
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = value });

        SenderOf(provider).Should().BeOfType<LoggingOtpSender>();
    }

    [Fact]
    public void TheModuleMigrator_IsRegisteredOnceEvenIfTheModuleIsAddedTwice()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = TestKeys.JwtSigningKey,
                ["Identity:Otp:HashKey"] = TestKeys.OtpHashKey,
                ["Identity:Terms:Version"] = "teste-1",
            }).Build();
        var services = new ServiceCollection();
        services.AddIdentityModule(configuration);
        services.AddIdentityModule(configuration);

        services.Where(descriptor => descriptor.ServiceType == typeof(IModuleMigrator)).Should().ContainSingle();
    }

    [Fact]
    public void TheInfrastructure_IsRegisteredWithTheRightLifetimes()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = TestKeys.JwtSigningKey,
                ["Identity:Otp:HashKey"] = TestKeys.OtpHashKey,
                ["Identity:Terms:Version"] = "teste-1",
            }).Build();
        var services = new ServiceCollection();
        services.AddIdentityModule(configuration);

        ServiceLifetime LifetimeOf<T>() => services.Single(descriptor => descriptor.ServiceType == typeof(T)).Lifetime;

        LifetimeOf<IOtpCodes>().Should().Be(ServiceLifetime.Singleton);
        LifetimeOf<IRefreshTokens>().Should().Be(ServiceLifetime.Singleton);
        LifetimeOf<IAccessTokens>().Should().Be(ServiceLifetime.Singleton);
        LifetimeOf<IOtpSender>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IUserRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<ILoginChallengeRepository>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<ISessionRepository>().Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void WithoutTheKeys_TheStartupValidationFailsAndNamesBothVariables()
    {
        using var provider = Build([], withDefaultKeys: false);

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        // Cada seção de opções falha por conta própria: a partida reúne as duas num AggregateException.
        var failures = act.Should().Throw<AggregateException>().Which.InnerExceptions
            .OfType<OptionsValidationException>().SelectMany(failure => failure.Failures);
        string.Join(' ', failures).Should().Contain("Jwt__SigningKey").And.Contain("Identity__Otp__HashKey");
    }

    [Fact]
    public void WithAProductionEnvironmentAndTheLogSender_TheStartupValidationFails()
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = "Log", ["env"] = "Production" });

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle()
            .Which.Should().Contain("produção");
    }

    [Fact]
    public void WithEverythingConfigured_TheStartupValidationPasses()
    {
        using var provider = Build([]);

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void TheModule_RefusesNullArguments()
    {
        var configuration = new ConfigurationBuilder().Build();

        var withoutServices = () => IdentityModuleExtensions.AddIdentityModule(null!, configuration);
        var withoutConfiguration = () => new ServiceCollection().AddIdentityModule(null!);

        withoutServices.Should().Throw<ArgumentNullException>();
        withoutConfiguration.Should().Throw<ArgumentNullException>();
    }

    private sealed class TestHostEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Zelafy.Tests";

        public string ContentRootPath { get; set; } = string.Empty;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
