using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Persistence;

namespace Zelafy.UnitTests.Persistence;

/// <summary>Monta o registro da persistência com uma configuração em memória, como o host faz com a real.</summary>
internal static class PersistenceSetup
{
    public const string Password = "pw-marker-123";

    public const string ValidConnectionString = $"Host=db.internal;Database=zelafy;Username=app;Password={Password}";

    // Ninguém escuta na porta 1: usar o banco falha na hora, e o que não usa o banco passa sem notar.
    public const string UnreachableConnectionString = $"Host=127.0.0.1;Port=1;Database=zelafy;Username=app;Password={Password}";

    public static IConfiguration Configuration(string? connectionString, string? readinessTimeout = null)
    {
        Dictionary<string, string?> settings = new();

        if (connectionString is not null)
        {
            settings["Postgres:ConnectionString"] = connectionString;
        }

        if (readinessTimeout is not null)
        {
            settings["Postgres:ReadinessTimeout"] = readinessTimeout;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    public static ServiceCollection Services(string? connectionString, string? readinessTimeout = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPersistence(Configuration(connectionString, readinessTimeout));
        return services;
    }

    public static ServiceProvider Provider(ServiceCollection services)
        => services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}
