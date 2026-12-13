using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zelafy.Persistence;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// A persistência e o CQRS de verdade num contêiner de DI com escopos validados, sem a API em volta: cada teste
/// cria os escopos como uma requisição faria. O log vai todo, em qualquer nível, para <see cref="Logs"/>.
/// </summary>
internal sealed class PersistenceHost : IAsyncDisposable
{
    // Ninguém escuta na porta 1: usar o banco falha na hora. A senha é falsa, para os testes a procurarem nos logs.
    public const string UnreachablePassword = "pw-marker-123";

    public const string UnreachableConnectionString =
        $"Host=127.0.0.1;Port=1;Database=zelafy;Username=app;Password={UnreachablePassword}";

    private readonly ServiceProvider _provider;

    private PersistenceHost(ServiceProvider provider, ListLoggerProvider logs)
    {
        _provider = provider;
        Logs = logs;
    }

    public ListLoggerProvider Logs { get; }

    public static PersistenceHost For(string connectionString, string? readinessTimeout = null)
    {
        var logs = new ListLoggerProvider();
        Dictionary<string, string?> settings = new() { ["Postgres:ConnectionString"] = connectionString };
        if (readinessTimeout is not null)
        {
            settings["Postgres:ReadinessTimeout"] = readinessTimeout;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddPersistence(configuration);
        services.AddCqrs(typeof(PersistenceHost).Assembly);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        return new PersistenceHost(provider, logs);
    }

    /// <summary>Um escopo novo, como o de uma requisição. Quem chama o termina, de forma síncrona ou assíncrona.</summary>
    public AsyncServiceScope CreateScope() => _provider.CreateAsyncScope();

    public IDatabaseProbe Probe => _provider.GetRequiredService<IDatabaseProbe>();

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
