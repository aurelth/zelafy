using Amazon;
using Amazon.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.Marketplace.Infrastructure.Storage;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>A configuração do armazenamento S3: o que a partida aceita, o que ela recusa e o cliente que sai dela.</summary>
public class S3StorageConfigurationTests
{
    // Valores fictícios, só para os testes: nenhum deles é uma chave de verdade.
    private const string SecretKey = "chave-secreta-de-teste-que-nunca-pode-aparecer-0000";

    private static DocumentStorageOptions Valid(Action<S3StorageOptions>? change = null)
    {
        var options = new DocumentStorageOptions
        {
            Storage = "S3",
            S3 = new S3StorageOptions
            {
                BucketName = "zelafy-dev-documentos",
                Region = "sa-east-1",
                AccessKeyId = "AKIAEXEMPLOFICTICIO0",
                SecretAccessKey = SecretKey,
            },
        };
        change?.Invoke(options.S3);
        return options;
    }

    private static ValidateOptionsResult Validate(DocumentStorageOptions options, string environment = "Dev")
        => new DocumentStorageOptionsValidator(new FakeHostEnvironment(environment)).Validate(null, options);

    [Theory]
    [InlineData("S3", "Dev")]
    [InlineData("s3", "Development")]
    [InlineData("S3", "Production")]
    [InlineData("S3", "Staging")]
    public void ACompleteS3Configuration_IsAccepted_InEveryEnvironment(string storage, string environment)
    {
        var options = Valid();
        options.Storage = storage;

        Validate(options, environment).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("")]
    [InlineData("Maiuscula")]
    [InlineData("com espaco")]
    [InlineData("-comeca-com-hifen")]
    [InlineData("termina-com-hifen-")]
    [InlineData("com_underline")]
    [InlineData("termina-com-quebra\n")]
    public void ABucketNameThatS3WouldRefuse_IsRefusedAtStartup(string bucket)
    {
        var result = Validate(Valid(s3 => s3.BucketName = bucket));

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:S3:BucketName");
    }

    [Fact]
    public void ABucketNameOfSixtyThreeCharacters_IsTheLargestAccepted()
    {
        Validate(Valid(s3 => s3.BucketName = new string('a', 63))).Succeeded.Should().BeTrue();
        Validate(Valid(s3 => s3.BucketName = new string('a', 64))).Failed.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("saopaulo")]
    [InlineData("SA-EAST-1")]
    [InlineData("sa-east")]
    [InlineData("sa east 1")]
    [InlineData("sa-east-1\n")]
    public void ARegionThatIsNotARegionName_IsRefusedAtStartup(string region)
    {
        var result = Validate(Valid(s3 => s3.Region = region));

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:S3:Region");
    }

    [Theory]
    [InlineData("sa-east-1")]
    [InlineData("us-east-1")]
    [InlineData("eu-central-1")]
    [InlineData("us-gov-west-1")]
    [InlineData("ap-southeast-2")]
    public void TheNamesOfRealRegions_AreAccepted(string region)
    {
        Validate(Valid(s3 => s3.Region = region)).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Marketplace:Documents:S3:AccessKeyId")]
    [InlineData("   ", "Marketplace:Documents:S3:AccessKeyId")]
    [InlineData("com espaco", "Marketplace:Documents:S3:AccessKeyId")]
    public void ABlankOrSpacedAccessKeyId_IsRefused(string value, string setting)
    {
        var result = Validate(Valid(s3 => s3.AccessKeyId = value));

        result.Failures.Should().ContainSingle().Which.Should().Contain(setting);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("chave com espaco")]
    [InlineData("chave-com-quebra\n")]
    public void ABlankSecretOrOneWithSpacesOrLineBreaks_IsRefused_AndTheMessageNeverRepeatsIt(string secret)
    {
        var result = Validate(Valid(s3 => s3.SecretAccessKey = secret));

        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:S3:SecretAccessKey");
        if (secret.Trim().Length != 0)
        {
            result.FailureMessage.Should().NotContain(secret.Trim());
        }
    }

    [Fact]
    public void EverythingThatIsWrong_IsReportedAtOnce_WithoutRepeatingAnyKey()
    {
        var options = Valid(s3 =>
        {
            s3.BucketName = "X";
            s3.Region = "nowhere";
            s3.AccessKeyId = string.Empty;
            s3.SecretAccessKey = "com espaco " + SecretKey;
            s3.ServiceUrl = "nao-e-um-endereco";
        });

        var result = Validate(options);

        result.Failures.Should().HaveCount(5);
        result.FailureMessage.Should().NotContain(SecretKey).And.NotContain("AKIA");
    }

    [Theory]
    [InlineData("nao-e-um-endereco")]
    [InlineData("ftp://servidor/s3")]
    [InlineData("/so/um/caminho")]
    public void AServiceUrlThatIsNotAnHttpAddress_IsRefused(string url)
    {
        var result = Validate(Valid(s3 => s3.ServiceUrl = url));

        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:S3:ServiceUrl");
    }

    [Fact]
    public void AnHttpServiceUrl_IsAcceptedExceptInProduction_WhereKeysAndPhotosCannotTravelInTheClear()
    {
        var options = Valid(s3 => s3.ServiceUrl = "http://127.0.0.1:9000");

        Validate(options, "Dev").Succeeded.Should().BeTrue();
        Validate(options, "Testing").Succeeded.Should().BeTrue();
        var production = Validate(options, "Production");

        production.Failures.Should().ContainSingle().Which.Should().Contain("ServiceUrl").And.Contain("https");
    }

    [Fact]
    public void AnHttpsServiceUrl_IsAcceptedInProduction()
    {
        Validate(Valid(s3 => s3.ServiceUrl = "https://s3.exemplo.com.br"), "Production").Succeeded.Should().BeTrue();
    }

    [Fact]
    public void TheS3Settings_AreIgnoredWhileTheStorageIsNotS3()
    {
        var options = Valid(s3 => s3.BucketName = "!");
        options.Storage = "Memory";

        Validate(options, "Dev").Succeeded.Should().BeTrue();
    }

    [Fact]
    public void WithoutServiceUrl_TheClientTalksToTheRegionEndpointOfAws()
    {
        var config = S3ClientFactory.CreateConfig(Valid().S3);

        config.RegionEndpoint.Should().Be(RegionEndpoint.SAEast1);
        config.ServiceURL.Should().BeNull();
        config.ForcePathStyle.Should().BeFalse();
    }

    [Fact]
    public void WithAServiceUrl_TheClientUsesItWithTheBucketInThePath_AndSignsForTheRegion()
    {
        var config = S3ClientFactory.CreateConfig(Valid(s3 => s3.ServiceUrl = "https://s3.exemplo.com.br").S3);

        config.ServiceURL.Should().StartWith("https://s3.exemplo.com.br");
        config.ForcePathStyle.Should().BeTrue();
        config.AuthenticationRegion.Should().Be("sa-east-1");
    }

    [Fact]
    public void TheClient_HasATimeoutAndFewRetries_AndOnlyChecksSumsWhenS3RequiresThem()
    {
        var config = S3ClientFactory.CreateConfig(Valid().S3);

        config.Timeout.Should().Be(TimeSpan.FromSeconds(30));
        config.MaxErrorRetry.Should().Be(2);
        config.RequestChecksumCalculation.Should().Be(RequestChecksumCalculation.WHEN_REQUIRED);
        config.ResponseChecksumValidation.Should().Be(ResponseChecksumValidation.WHEN_REQUIRED);
    }

    private static Dictionary<string, string?> S3Settings() => new()
    {
        ["Marketplace:Documents:Storage"] = "S3",
        ["Marketplace:Documents:S3:BucketName"] = "zelafy-dev-documentos",
        ["Marketplace:Documents:S3:Region"] = "sa-east-1",
        ["Marketplace:Documents:S3:AccessKeyId"] = "AKIAEXEMPLOFICTICIO0",
        ["Marketplace:Documents:S3:SecretAccessKey"] = SecretKey,
    };

    [Fact]
    public void TheS3Storage_IsChosenByConfiguration_AndIsTheSameForTheWholeProcess()
    {
        using var provider = MarketplaceModuleRegistrationTests.Build(S3Settings());

        var first = provider.GetRequiredService<IDocumentStorage>();
        using var scope = provider.CreateScope();
        var inAScope = scope.ServiceProvider.GetRequiredService<IDocumentStorage>();

        first.Should().BeOfType<S3DocumentStorage>();
        inAScope.Should().BeSameAs(first);
        provider.GetRequiredService<IStartupValidator>().Invoking(validator => validator.Validate()).Should().NotThrow();
    }

    [Fact]
    public void AnS3StorageWithoutItsSettings_FailsTheStartupValidation_AndTheFailureNamesEverySettingThatIsMissing()
    {
        using var provider = MarketplaceModuleRegistrationTests.Build(new() { ["Marketplace:Documents:Storage"] = "S3" }, environment: "Production");

        var act = () => provider.GetRequiredService<IStartupValidator>().Validate();

        var failures = act.Should().Throw<OptionsValidationException>().Which.Failures.ToList();
        failures.Should().HaveCount(4);
        failures.Should().Contain(failure => failure.Contains("BucketName", StringComparison.Ordinal));
        failures.Should().Contain(failure => failure.Contains("Region", StringComparison.Ordinal));
        failures.Should().Contain(failure => failure.Contains("AccessKeyId", StringComparison.Ordinal));
        failures.Should().Contain(failure => failure.Contains("SecretAccessKey", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheS3Storage_IsDisposedWithTheContainer_SoTheClientIsReleased()
    {
        var provider = MarketplaceModuleRegistrationTests.Build(S3Settings());
        var storage = (S3DocumentStorage)provider.GetRequiredService<IDocumentStorage>();

        provider.Dispose();

        var act = () => storage.Open("verification/x/selfie/y", default);
        await act.Should().ThrowAsync<ObjectDisposedException>();
    }
}
