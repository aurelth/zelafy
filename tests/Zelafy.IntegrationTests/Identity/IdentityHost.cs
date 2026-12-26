using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Infrastructure;
using Zelafy.IntegrationTests.Persistence;
using Zelafy.Persistence;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.Storage;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// A persistência e o módulo Identity de verdade, sem a API em volta, sobre um banco de teste. Cada chamada de
/// <see cref="Send"/> abre o próprio escopo, como uma requisição: é assim que os testes de corrida disparam várias
/// ao mesmo tempo. O remetente do código é o <see cref="CapturingOtpSender"/>.
/// </summary>
internal sealed class IdentityHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private IdentityHost(ServiceProvider provider, CapturingOtpSender sender, ListLoggerProvider logs)
    {
        _provider = provider;
        Sender = sender;
        Logs = logs;
    }

    public CapturingOtpSender Sender { get; }

    public ListLoggerProvider Logs { get; }

    /// <summary>
    /// Os tetos de SMS do sistema inteiro nos testes: a maioria das classes de teste divide um banco e cria muitos
    /// desafios, e o teto de produção os barraria. Os testes do teto passam os seus em <paramref name="settings"/>.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string?> UnlimitedSms = new Dictionary<string, string?>
    {
        ["Identity:Otp:MaxSmsPerHour"] = "100000",
        ["Identity:Otp:MaxSmsPerDay"] = "100000",
    };

    public static IdentityHost For(
        string connectionString,
        bool migrateOnStart = false,
        IReadOnlyDictionary<string, string?>? settings = null,
        CapturingOtpSender? sender = null)
    {
        var logs = new ListLoggerProvider();
        sender ??= new CapturingOtpSender();
        var values = new Dictionary<string, string?>(UnlimitedSms)
        {
            ["Postgres:ConnectionString"] = connectionString,
            ["Postgres:MigrateOnStart"] = migrateOnStart ? "true" : "false",
            ["Jwt:SigningKey"] = TestKeys.JwtSigningKey,
            ["Identity:Otp:HashKey"] = TestKeys.OtpHashKey,
            ["Identity:Terms:Version"] = "teste-1",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            values[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment());
        services.AddScoped<IOtpSender>(_ => sender);
        services.AddPersistence(configuration);
        services.AddFileStorage(configuration);
        services.AddIdentityModule(configuration);

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        return new IdentityHost(provider, sender, logs);
    }

    /// <summary>Um host sobre um banco novo já migrado, pelo caminho da partida (o MigrationRunner).</summary>
    public static async Task<IdentityHost> Migrated(
        string connectionString,
        IReadOnlyDictionary<string, string?>? settings = null,
        CapturingOtpSender? sender = null)
    {
        var host = For(connectionString, migrateOnStart: true, settings, sender);
        await host.RunHostedServices();
        return host;
    }

    public async Task RunHostedServices()
    {
        foreach (var service in _provider.GetServices<IHostedService>())
        {
            await service.StartAsync(CancellationToken.None);
        }
    }

    public AsyncServiceScope CreateScope() => _provider.CreateAsyncScope();

    /// <summary>Um comando, no escopo próprio de uma requisição.</summary>
    public async Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command)
    {
        await using var scope = CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Dispatch(command);
    }

    public async Task<Result> Send(ICommand command)
    {
        await using var scope = CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Dispatch(command);
    }

    public async Task<Result<TResponse>> Ask<TResponse>(IQuery<TResponse> query)
    {
        await using var scope = CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IQueryDispatcher>().Dispatch(query);
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "Zelafy.IntegrationTests";

        public string ContentRootPath { get; set; } = string.Empty;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

/// <summary>Um banco só da classe de testes, já migrado pelo caminho real. Os testes se isolam por celular novo.</summary>
public sealed class IdentityDatabase : IAsyncLifetime
{
    public TestDatabase Database { get; private set; } = null!;

    internal IdentityHost Host { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.Create();
        Host = await IdentityHost.Migrated(Database.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        await Host.DisposeAsync();
        await Database.DisposeAsync();
    }
}
