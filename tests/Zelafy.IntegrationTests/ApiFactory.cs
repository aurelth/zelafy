using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog.Core;
using Zelafy.Api.Endpoints;
using Zelafy.Api.Versioning;
using Zelafy.PostalCodes;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests;

/// <summary>
/// A API de verdade (o mesmo Program), em memória, com os endpoints de teste e três escutas: o log, os rastros
/// e as métricas que ela produz. É público porque o xunit exige.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    internal const string Version = "sha-test123";

    // Uma cadeia que passa na validação da partida e nunca é usada: os testes que não falam com o banco não precisam dele.
    internal const string UnusedConnectionString = "Host=localhost;Database=unused;Username=unused;Password=unused";

    internal CapturingSink Logs { get; } = new();

    internal List<Activity> Traces { get; } = [];

    internal List<Metric> Metrics { get; } = [];

    protected virtual string EnvironmentName => "Testing";

    protected virtual string PostgresConnectionString => UnusedConnectionString;

    // Os testes de login falam com o banco de verdade e precisam da transação real; os demais não.
    protected virtual bool UseFakeAtomicWork => true;

    internal PostalServicesStub PostalServices { get; } = new();

    // Onde os testes guardam as fotos dos documentos: na memória do processo de teste. A produção não aceita isso, e o
    // host de produção dos testes (ProductionApiFactory) fica sem armazenamento, como o servidor ainda está.
    protected virtual string DocumentStorage => "Memory";

    // Quem recebe os pagamentos nos testes: o provedor de mentira. A produção também não o aceita.
    private string PaymentProvider => EnvironmentName == "Production" ? string.Empty : "Simulated";

    // Prazo da checagem de prontidão; nulo deixa valer o padrão da aplicação.
    protected virtual string? ReadinessTimeout => null;

    // Nível de log forçado; nulo deixa valer o do appsettings.json do ambiente.
    protected virtual string? MinimumLevel => "Debug";

    // Valores de configuração que um teste específico troca (por exemplo, os tetos de SMS); valem por último.
    protected virtual IReadOnlyDictionary<string, string?> ExtraSettings { get; } = new Dictionary<string, string?>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting(AppVersion.Variable, Version);
        builder.UseSetting("Postgres:ConnectionString", PostgresConnectionString);

        // Chaves de teste: fictícias e previsíveis, só valem aqui. Sem elas a API não sobe (validação da partida).
        builder.UseSetting("Jwt:SigningKey", TestKeys.JwtSigningKey);
        builder.UseSetting("Identity:Otp:HashKey", TestKeys.OtpHashKey);

        // Os testes que não falam de limite de pedidos fazem muitos pedidos do mesmo "endereço" (nenhum): sem isto
        // bateriam no limite de produção. Os testes do limite sobrescrevem estes valores.
        foreach (var rule in new[] { "AuthCode", "AuthVerify", "AuthGeneral", "DocumentUpload", "PostalCode", "OrderSubmit" })
        {
            builder.UseSetting($"RateLimiting:{rule}:PermitLimit", "100000");
        }

        builder.UseSetting("Marketplace:Documents:Storage", DocumentStorage);

        // As rotinas dos avisos por SMS e dos pagamentos ficam desligadas: os testes as chamam na hora que querem, em vez de
        // depender de um relógio. Quem quer a rotina de verdade liga de novo em ExtraSettings.
        builder.UseSetting("Marketplace:Notices:PollInterval", "00:00:00");
        builder.UseSetting("Marketplace:Hiring:PollInterval", "00:00:00");

        // Uma taxa de teste, inventada: a de verdade só existe no ambiente.
        builder.UseSetting("Marketplace:Hiring:FeeBasisPoints", "1000");
        builder.UseSetting("Payments:Provider", PaymentProvider);

        // O teto de SMS do sistema inteiro: os testes de login dividem um banco e criam muitos desafios. Os testes do
        // teto trocam estes valores em ExtraSettings, mais abaixo.
        builder.UseSetting("Identity:Otp:MaxSmsPerHour", "100000");
        builder.UseSetting("Identity:Otp:MaxSmsPerDay", "100000");

        if (ReadinessTimeout is not null)
        {
            builder.UseSetting("Postgres:ReadinessTimeout", ReadinessTimeout);
        }

        if (MinimumLevel is not null)
        {
            builder.UseSetting("Serilog:MinimumLevel:Default", MinimumLevel);
        }

        foreach (var (key, value) in ExtraSettings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILogEventSink>(Logs);

            // Nenhum teste sai para a internet: os serviços de CEP são estes, de mentira.
            services.AddHttpClient(HttpPostalCodeDirectory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => PostalServices);
            services.AddSingleton<IStartupFilter, RemoteIpStartupFilter>();
            services.AddSingleton<SlowSignal>();
            services.AddEndpointModules(typeof(TestEndpoints).Assembly);
            services.AddCqrs(typeof(TestEndpoints).Assembly);

            if (UseFakeAtomicWork)
            {
                services.AddScoped<IAtomicWork, NoOpAtomicWork>();
            }

            services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddInMemoryExporter(Traces));
            services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(Metrics));
        });
    }
}

/// <summary>O host como roda em produção: sem o nível de log forçado, vale o do appsettings.json.</summary>
public sealed class ProductionApiFactory : ApiFactory
{
    protected override string EnvironmentName => "Production";

    protected override string DocumentStorage => string.Empty;

    protected override string? MinimumLevel => null;
}
