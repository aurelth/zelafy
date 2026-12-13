using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Hosting;

internal static class TelemetryExtensions
{
    /// <summary>
    /// Rastros e métricas por OpenTelemetry: a requisição HTTP e cada comando e consulta do pipeline do CQRS,
    /// no mesmo rastro (o "traceId" do log e da resposta de erro). Ainda sem exportador: ele entra com a
    /// ferramenta que vai receber os dados, na fatia do Docker e do compose.
    /// </summary>
    public static WebApplicationBuilder AddZelafyTelemetry(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(LoggingExtensions.ApplicationName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options =>
                    // A checagem de saúde roda a cada poucos segundos, em cada ambiente: só faria ruído.
                    options.Filter = context => !context.Request.Path.StartsWithSegments(HealthPath))
                .AddSource(CqrsTelemetry.Name))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddMeter(CqrsTelemetry.Name));

        return builder;
    }

    internal const string HealthPath = "/healthz";
}
