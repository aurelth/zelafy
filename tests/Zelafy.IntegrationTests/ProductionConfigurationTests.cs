using Serilog.Events;

namespace Zelafy.IntegrationTests;

public class ProductionConfigurationTests(ProductionApiFactory factory) : IClassFixture<ProductionApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task InProduction_TheLevelComesFromTheConfigurationFile_SoDebugIsOff()
    {
        var health = TestClient.NewId();
        var version = TestClient.NewId();

        await _client.GetAs("/healthz", health);
        await _client.GetAs("/api/version", version);

        await Wait.Until(
            () => factory.Logs.OfRequest(version).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        factory.Logs.OfRequest(health).Should().BeEmpty("a checagem de saúde é Debug e a produção registra a partir de Information");
        factory.Logs.Events.Should().NotContain(logEvent => logEvent.Level == LogEventLevel.Debug);
    }

    [Fact]
    public async Task InProduction_TheFrameworkIsQuiet()
    {
        var id = TestClient.NewId();

        await _client.GetAs("/api/version", id);

        await Wait.Until(
            () => factory.Logs.OfRequest(id).Any(logEvent => logEvent.IsRequestLog()),
            "o log da requisição aparecer");
        factory.Logs.Events
            .Where(logEvent => logEvent.Source()?.StartsWith("Microsoft", StringComparison.Ordinal) == true)
            .Should().OnlyContain(logEvent => logEvent.Level >= LogEventLevel.Warning);
    }

    [Fact]
    public void InProduction_ThePhotosOfDocumentsCannotBeKeptInMemory_TheApiRefusesToStart()
    {
        using var withMemory = new ProductionWithMemoryStorageApiFactory();

        var start = () => withMemory.CreateClient();

        var failure = start.Should().Throw<Exception>().Which;
        Flatten(failure).Should().Contain("Marketplace:Documents:Storage");
    }

    [Fact]
    public void InProduction_TheS3StorageWithoutItsBucket_TheApiRefusesToStart_AndNeverEchoesTheKeys()
    {
        using var incomplete = new ProductionWithS3ApiFactory(new Dictionary<string, string?>
        {
            ["Marketplace:Documents:S3:AccessKeyId"] = ProductionWithS3ApiFactory.FakeAccessKeyId,
            ["Marketplace:Documents:S3:SecretAccessKey"] = ProductionWithS3ApiFactory.FakeSecret,
        });

        var start = () => incomplete.CreateClient();

        var failure = Flatten(start.Should().Throw<Exception>().Which);
        failure.Should().Contain("Marketplace:Documents:S3:BucketName").And.Contain("Marketplace:Documents:S3:Region");
        failure.Should().NotContain(ProductionWithS3ApiFactory.FakeSecret).And.NotContain(ProductionWithS3ApiFactory.FakeAccessKeyId);
    }

    [Fact]
    public void InProduction_TheS3StorageOverPlainHttp_TheApiRefusesToStart()
    {
        using var clear = new ProductionWithS3ApiFactory(new Dictionary<string, string?>
        {
            ["Marketplace:Documents:S3:BucketName"] = "zelafy-producao-documentos",
            ["Marketplace:Documents:S3:Region"] = "sa-east-1",
            ["Marketplace:Documents:S3:AccessKeyId"] = ProductionWithS3ApiFactory.FakeAccessKeyId,
            ["Marketplace:Documents:S3:SecretAccessKey"] = ProductionWithS3ApiFactory.FakeSecret,
            ["Marketplace:Documents:S3:ServiceUrl"] = "http://s3.exemplo.com.br",
        });

        var start = () => clear.CreateClient();

        Flatten(start.Should().Throw<Exception>().Which).Should().Contain("ServiceUrl").And.Contain("https");
    }

    [Fact]
    public void InProduction_ThePaymentOfPretend_IsRefusedAtTheStart()
    {
        using var pretend = new ProductionWithS3ApiFactory(new Dictionary<string, string?>
        {
            ["Marketplace:Documents:Storage"] = string.Empty,
            ["Payments:Provider"] = "Simulated",
        });

        var failure = Record.Exception(() => pretend.CreateClient());

        Flatten(failure).Should().Contain("Payments:Provider");
    }

    [Fact]
    public void InProduction_ACompleteS3Configuration_LetsTheApiStartWithoutTouchingTheNetwork()
    {
        using var complete = new ProductionWithS3ApiFactory(new Dictionary<string, string?>
        {
            ["Marketplace:Documents:S3:BucketName"] = "zelafy-producao-documentos",
            ["Marketplace:Documents:S3:Region"] = "sa-east-1",
            ["Marketplace:Documents:S3:AccessKeyId"] = ProductionWithS3ApiFactory.FakeAccessKeyId,
            ["Marketplace:Documents:S3:SecretAccessKey"] = ProductionWithS3ApiFactory.FakeSecret,
        });

        var start = () => complete.CreateClient();

        start.Should().NotThrow("a partida só confere a configuração: o bucket só é falado quando alguém envia uma foto");
    }

    private static string Flatten(Exception exception)
    {
        List<string> messages = [];
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
            if (current is AggregateException aggregate)
            {
                messages.AddRange(aggregate.InnerExceptions.Select(inner => inner.Message));
            }

            if (current is Microsoft.Extensions.Options.OptionsValidationException validation)
            {
                messages.AddRange(validation.Failures);
            }
        }

        return string.Join('\n', messages);
    }
}

/// <summary>O host de produção com o armazenamento em memória, que a produção não aceita.</summary>
public sealed class ProductionWithMemoryStorageApiFactory : ApiFactory
{
    protected override string EnvironmentName => "Production";

    protected override string DocumentStorage => "Memory";

    protected override string? MinimumLevel => null;
}

/// <summary>O host de produção com o armazenamento S3 e a configuração que cada teste combina.</summary>
public sealed class ProductionWithS3ApiFactory(IReadOnlyDictionary<string, string?> s3Settings) : ApiFactory
{
    // Fictícios: só valem aqui, e os testes conferem que nenhum dos dois aparece numa mensagem de erro.
    internal const string FakeAccessKeyId = "AKIAFICTICIODEPRODUCAO";

    internal const string FakeSecret = "segredo-ficticio-de-producao-que-nao-pode-vazar";

    protected override string EnvironmentName => "Production";

    protected override string DocumentStorage => "S3";

    protected override string? MinimumLevel => null;

    protected override IReadOnlyDictionary<string, string?> ExtraSettings { get; } = s3Settings;
}
