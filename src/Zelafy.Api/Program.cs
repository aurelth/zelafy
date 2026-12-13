using Zelafy.Api.Endpoints;
using Zelafy.Api.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddZelafyLogging();
builder.AddZelafyTelemetry();
builder.Services.AddZelafyApi();

var app = builder.Build();

app.UseZelafyPipeline();
app.MapEndpointModules();

app.Run();

// Único tipo público da API: os testes de integração precisam dele para subir o host (WebApplicationFactory).
public partial class Program;
