using Serilog;
using Serilog.Formatting.Compact;
using Zelafy.Api.Versioning;

namespace Zelafy.Api.Hosting;

internal static class LoggingExtensions
{
    public const string ApplicationName = "Zelafy.Api";

    private const string DevelopmentTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}";

    /// <summary>
    /// Serilog como único destino dos logs. Níveis e redefinições por categoria vêm da configuração
    /// (appsettings e variáveis de ambiente "Serilog__MinimumLevel__..."), então cada ambiente tem o seu
    /// sem recompilar. Em Development o console é legível; nos demais ambientes é JSON, uma linha por evento,
    /// para o Docker guardar e a ferramenta de logs ler.
    /// </summary>
    public static WebApplicationBuilder AddZelafyLogging(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Host.UseSerilog(
            (context, services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(context.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.With<RequestScopeCleaner>()
                    .Enrich.WithProperty("Application", ApplicationName)
                    .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
                    .Enrich.WithProperty("Version", services.GetRequiredService<AppVersionInfo>().Value);

                if (context.HostingEnvironment.IsDevelopment())
                {
                    logger.WriteTo.Console(outputTemplate: DevelopmentTemplate);
                }
                else
                {
                    logger.WriteTo.Console(new RenderedCompactJsonFormatter());
                }
            },
            preserveStaticLogger: true,
            writeToProviders: false);

        return builder;
    }
}
