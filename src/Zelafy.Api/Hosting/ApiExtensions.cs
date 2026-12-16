using Serilog;
using Serilog.AspNetCore;
using Serilog.Events;
using Zelafy.Api.Endpoints;
using Zelafy.Api.Http;
using Zelafy.Api.Versioning;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Hosting;

internal static class ApiExtensions
{
    public static IServiceCollection AddZelafyApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(provider => AppVersion.ResolveFrom(provider.GetRequiredService<IConfiguration>()));
        services.AddZelafyProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddEndpointModules(typeof(Program).Assembly);
        services.AddCqrs(typeof(Program).Assembly);

        return services;
    }

    /// <summary>
    /// A ordem importa: o IP real do cliente vem primeiro, porque tudo o que vem depois (o limite de pedidos) o usa;
    /// a correlação vem em seguida (vale até para o log da requisição e para o 500); o log da requisição envolve o
    /// tratador de exceção, para registrar o status final; as páginas de status transformam 404, 405 e semelhantes em
    /// ProblemDetails (inclusive o 401 de quem não manda o token); o limite de pedidos vem antes da autenticação,
    /// para barrar o excesso antes do trabalho de validar um token, e já dentro do log, para o 429 ser registrado; o teto
    /// do corpo vem logo depois, para o arquivo grande demais ser barrado antes de qualquer leitura; a autenticação vem
    /// depois, para o 401 e o 403 também passarem pelas páginas de status.
    /// </summary>
    public static WebApplication UseZelafyPipeline(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseForwardedHeaders();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            ConfigureRequestLogging(options);

            // Sem isto o log da requisição usaria o logger estático do Serilog, que este projeto não preenche de propósito.
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRateLimiter();
        app.Use(RequestBodyLimit.Apply);
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    // Uma linha por requisição, sem caminho real, sem query string e sem corpo: só método, padrão da rota,
    // status e duração. Quem precisa de mais detalhe usa o rastro (traceId).
    private static void ConfigureRequestLogging(RequestLoggingOptions options)
    {
        options.MessageTemplate = "HTTP {RequestMethod:l} {RequestRoute:l} responded {StatusCode} in {Elapsed:0.0000} ms";
        options.GetMessageTemplateProperties = (context, _, elapsedMs, statusCode) =>
        [
            new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
            new LogEventProperty("RequestRoute", new ScalarValue(RequestRoute.Of(context))),
            new LogEventProperty("StatusCode", new ScalarValue(statusCode)),
            new LogEventProperty("Elapsed", new ScalarValue(elapsedMs)),
        ];
        options.GetLevel = (context, _, exception) =>
        {
            if (exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            {
                return LogEventLevel.Error;
            }

            return context.Request.Path.StartsWithSegments(TelemetryExtensions.HealthPath)
                ? LogEventLevel.Debug
                : LogEventLevel.Information;
        };
    }
}
