using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Identity.Infrastructure;
using Zelafy.Identity.Infrastructure.Delivery;
using Zelafy.Identity.Infrastructure.Security;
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

    /// <summary>A única falha que a validação da partida acusa.</summary>
    private static string StartupFailure(ServiceProvider provider)
    {
        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        return act.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle().Subject;
    }

    private static IOtpSender SenderOf(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOtpSender>();
    }

    private static ITextSender TextSenderOf(ServiceProvider provider)
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ITextSender>();
    }

    [Fact]
    public void WithoutASenderConfigured_NoticesCannotBeSentEither()
    {
        using var provider = Build([]);

        TextSenderOf(provider).Should().BeOfType<UnavailableTextSender>();
    }

    [Theory]
    [InlineData("Log")]
    [InlineData("log")]
    public void TheLogSender_AlsoDecidesTheNoticeSender(string value)
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = value });

        TextSenderOf(provider).Should().BeOfType<LoggingTextSender>();
    }

    [Theory]
    [InlineData("Brevo")]
    [InlineData("brevo")]
    public void TheBrevoSender_AlsoDecidesTheNoticeSender(string value)
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = value, ["Identity:Otp:Brevo:ApiKey"] = "xkeysib-chave-ficticia-0123456789" });

        TextSenderOf(provider).Should().BeOfType<BrevoTextSender>();
    }

    [Fact]
    public void EnteringWithoutTheCode_IsOffByDefault()
    {
        using var provider = Build([]);

        provider.GetRequiredService<IOptions<DirectLoginOptions>>().Value.Enabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("Dev")]
    [InlineData("dev")]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void EnteringWithoutTheCode_IsAcceptedWhereDevelopmentHappens_AndKeepsTheNoticesInTheLog(string environment)
    {
        using var provider = Build(DirectLoginThroughBrevo(environment));

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().NotThrow();
        TextSenderOf(provider).Should().BeOfType<LoggingTextSender>("ninguém provou que o celular é seu");
        SenderOf(provider).Should().BeOfType<BrevoOtpSender>("o Admin continua entrando com o código por SMS");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Homologacao")]
    public void EnteringWithoutTheCode_AnywhereElse_StopsTheStartup(string environment)
    {
        using var provider = Build(DirectLoginThroughBrevo(environment));

        StartupFailure(provider).Should().Contain("Identity:DirectLogin:Enabled").And.Contain($"'{environment}'");
    }

    private static Dictionary<string, string?> DirectLoginThroughBrevo(string environment) => new()
    {
        ["Identity:DirectLogin:Enabled"] = "true",
        ["Identity:Otp:Sender"] = "Brevo",
        ["Identity:Otp:Brevo:ApiKey"] = "xkeysib-chave-ficticia-0123456789",
        ["env"] = environment,
    };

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

    [Theory]
    [InlineData("Brevo")]
    [InlineData("brevo")]
    public void TheBrevoSender_IsChosenByConfiguration(string value)
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = value, ["Identity:Otp:Brevo:ApiKey"] = "xkeysib-chave-ficticia-0123456789" });

        SenderOf(provider).Should().BeOfType<BrevoOtpSender>();
    }

    [Fact]
    public void TheBrevoSettings_AreBoundFromTheConfiguration()
    {
        using var provider = Build(new()
        {
            ["Identity:Otp:Sender"] = "Brevo",
            ["Identity:Otp:Brevo:ApiKey"] = "xkeysib-chave-ficticia-0123456789",
            ["Identity:Otp:Brevo:SenderName"] = "ZelafyDev",
            ["Identity:Otp:Brevo:Timeout"] = "00:00:05",
        });

        var brevo = provider.GetRequiredService<IOptions<OtpInfrastructureOptions>>().Value.Brevo;

        brevo.ApiKey.Should().Be("xkeysib-chave-ficticia-0123456789");
        brevo.SenderName.Should().Be("ZelafyDev");
        brevo.Timeout.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void WithTheBrevoSenderAndNoKey_TheStartupValidationFailsAndNamesTheVariable()
    {
        using var provider = Build(new() { ["Identity:Otp:Sender"] = "Brevo" });

        StartupFailure(provider).Should().Contain("Identity__Otp__Brevo__ApiKey");
    }

    [Fact]
    public void WithTheBrevoSenderAndAKey_TheStartupValidationPasses_EvenInProduction()
    {
        using var provider = Build(new()
        {
            ["Identity:Otp:Sender"] = "Brevo",
            ["Identity:Otp:Brevo:ApiKey"] = "xkeysib-chave-ficticia-0123456789",
            ["env"] = "Production",
        });

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void TheBrevoHttpClient_IsRegisteredWithTheApiAddress_AndNoClientTimeout()
    {
        using var provider = Build([]);

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(BrevoSmsClient.HttpClientName);

        client.BaseAddress.Should().Be(new Uri("https://api.brevo.com/"));
        client.Timeout.Should().Be(System.Threading.Timeout.InfiniteTimeSpan, "o prazo de cada envio é o da configuração, aplicado pelo remetente");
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
        LifetimeOf<ITextSender>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IUserDirectory>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IUserContacts>().Should().Be(ServiceLifetime.Scoped);
        LifetimeOf<IUserTextMessages>().Should().Be(ServiceLifetime.Scoped);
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

        StartupFailure(provider).Should().Contain("produção");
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
