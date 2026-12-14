using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Zelafy.SharedKernel.Persistence;

namespace Zelafy.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registra o acesso ao PostgreSQL: a configuração (validada na partida), o <see cref="NpgsqlDataSource"/> com o
    /// pool (um por processo), a transação compartilhada (<see cref="IAtomicWork"/> e <see cref="IDbSession"/>, a
    /// mesma instância por escopo), a checagem de prontidão e o executor das migrations dos módulos (só age se
    /// <c>Postgres:MigrateOnStart</c> estiver ligado). Nada conecta ao banco até alguém usar. Um host que já
    /// registrou o próprio <see cref="IAtomicWork"/> (os testes, por exemplo) fica com o dele.
    /// </summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<PostgresOptions>()
            .Bind(configuration.GetSection(PostgresOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PostgresOptions>, PostgresOptionsValidator>());

        services.TryAddSingleton(CreateDataSource);
        services.TryAddScoped<AtomicWork>();
        services.TryAddScoped<IAtomicWork>(provider => provider.GetRequiredService<AtomicWork>());
        services.TryAddScoped<IDbSession>(provider => provider.GetRequiredService<AtomicWork>());
        services.TryAddSingleton<IDatabaseProbe, DatabaseProbe>();
        services.TryAddSingleton<IMigrationLock, PostgresMigrationLock>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, MigrationRunner>());

        return services;
    }

    private static NpgsqlDataSource CreateDataSource(IServiceProvider provider)
    {
        // Se a configuração for inválida, o Value lança OptionsValidationException com a razão (sem a senha).
        var options = provider.GetRequiredService<IOptions<PostgresOptions>>().Value;

        var builder = new NpgsqlDataSourceBuilder(options.ConnectionString);
        builder.UseLoggerFactory(provider.GetService<ILoggerFactory>());

        return builder.Build();
    }
}
