using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Security;
using Zelafy.TestSupport;

namespace Zelafy.UnitTests.SharedKernel.Security;

public class JwtOptionsTests
{
    private static JwtOptions Valid() => new() { SigningKey = TestKeys.JwtSigningKey };

    private static ValidateOptionsResult Validate(JwtOptions options)
    {
        // O validador é interno ao SharedKernel: o caminho público é o registro, e é por ele que se prova.
        var services = new ServiceCollection();
        services.AddJwtOptions(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();

        return provider.GetServices<IValidateOptions<JwtOptions>>().Single().Validate(null, options);
    }

    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var services = new ServiceCollection();
        services.AddJwtOptions(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider();
    }

    [Fact]
    public void TheDefaults_AreTheApprovedOnes()
    {
        var options = new JwtOptions();

        options.Issuer.Should().Be("zelafy");
        options.Audience.Should().Be("zelafy-app");
        options.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(15));
        options.SigningKey.Should().BeEmpty("não existe chave padrão: sem configuração a API não sobe");
    }

    [Fact]
    public void AValidConfiguration_Passes()
    {
        Validate(Valid()).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void WithoutTheKey_TheFailureTellsHowToSetIt()
    {
        var result = Validate(new JwtOptions());

        result.Failures.Should().ContainSingle().Which.Should().Contain("Jwt__SigningKey");
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("isto não é base64!!")]
    public void AnInvalidKey_IsRefusedWithoutEchoingIt(string key)
    {
        var result = Validate(new JwtOptions { SigningKey = key });

        var failure = result.Failures.Should().ContainSingle().Subject;
        failure.Should().Contain("Jwt:SigningKey");
        failure.Should().NotContain(key);
    }

    [Fact]
    public void AKeyThatIsTooShort_IsRefusedWithoutEchoingItsText()
    {
        var shortKey = TestKeys.Base64(1, SecretKeys.MinimumBytes - 1);

        var result = Validate(new JwtOptions { SigningKey = shortKey });

        result.Failures.Should().ContainSingle().Which.Should().NotContain(shortKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ABlankIssuerOrAudience_IsRefusedAndNamed(string blank)
    {
        var issuer = Validate(new JwtOptions { SigningKey = TestKeys.JwtSigningKey, Issuer = blank });
        var audience = Validate(new JwtOptions { SigningKey = TestKeys.JwtSigningKey, Audience = blank });

        issuer.Failures.Should().ContainSingle().Which.Should().Contain("Jwt:Issuer");
        audience.Failures.Should().ContainSingle().Which.Should().Contain("Jwt:Audience");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:05:00")]
    [InlineData("01:00:01")]
    [InlineData("1.00:00:00")]
    public void ALifetimeOutOfRange_IsRefusedAndNamed(string lifetime)
    {
        var options = Valid();
        options.AccessTokenLifetime = TimeSpan.Parse(lifetime, System.Globalization.CultureInfo.InvariantCulture);

        Validate(options).Failures.Should().ContainSingle().Which.Should().Contain("Jwt:AccessTokenLifetime");
    }

    [Theory]
    [InlineData("00:00:01")]
    [InlineData("00:15:00")]
    [InlineData("01:00:00")]
    public void ALifetimeInsideTheRange_Passes(string lifetime)
    {
        var options = Valid();
        options.AccessTokenLifetime = TimeSpan.Parse(lifetime, System.Globalization.CultureInfo.InvariantCulture);

        Validate(options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void TheConfiguration_IsBoundFromTheJwtSection()
    {
        using var provider = Build(new()
        {
            ["Jwt:SigningKey"] = TestKeys.JwtSigningKey,
            ["Jwt:Issuer"] = "outro",
            ["Jwt:AccessTokenLifetime"] = "00:10:00",
        });

        var options = provider.GetRequiredService<IOptions<JwtOptions>>().Value;

        options.Issuer.Should().Be("outro");
        options.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(10));
        options.KeyBytes().Should().HaveCount(TestKeys.Length);
    }

    [Fact]
    public void AMissingKey_StopsTheStartup()
    {
        using var provider = Build([]);

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        act.Should().Throw<OptionsValidationException>().Which.Message.Should().Contain("Jwt__SigningKey");
    }

    [Fact]
    public void RegisteringTwice_DoesNotDuplicateTheValidation()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        services.AddJwtOptions(configuration);
        services.AddJwtOptions(configuration);
        using var provider = services.BuildServiceProvider();

        provider.GetServices<IValidateOptions<JwtOptions>>().Should().ContainSingle();
        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();
        act.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle(
            "o módulo e a API registram a mesma coisa: a falha não pode aparecer em dobro");
    }

    [Fact]
    public void KeyBytes_OfAnInvalidKey_Throws()
    {
        var act = () => new JwtOptions { SigningKey = "curta" }.KeyBytes();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void TheRegistration_RefusesMissingArguments()
    {
        var services = new ServiceCollection();

        var withoutServices = () => JwtServiceCollectionExtensions.AddJwtOptions(null!, new ConfigurationBuilder().Build());
        var withoutConfiguration = () => services.AddJwtOptions(null!);

        withoutServices.Should().Throw<ArgumentNullException>();
        withoutConfiguration.Should().Throw<ArgumentNullException>();
    }
}
