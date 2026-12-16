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
