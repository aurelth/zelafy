using Zelafy.Api.Endpoints;
using Zelafy.Api.Hosting;
using Zelafy.Identity.Infrastructure;
using Zelafy.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddZelafyLogging();
builder.AddZelafyTelemetry();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddZelafyForwardedHeaders(builder.Configuration);
builder.Services.AddZelafyRateLimiting(builder.Configuration);
builder.Services.AddZelafyAuthentication(builder.Configuration);
builder.Services.AddZelafyApi();

var app = builder.Build();

app.UseZelafyPipeline();
app.MapEndpointModules();

app.Run();

// Único tipo público da API: os testes de integração precisam dele para subir o host (WebApplicationFactory).
public partial class Program;
