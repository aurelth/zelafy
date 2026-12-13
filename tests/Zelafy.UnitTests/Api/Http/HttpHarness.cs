using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Api.Http;

namespace Zelafy.UnitTests.Api.Http;

/// <summary>
/// Monta o mínimo de um host (ProblemDetails registrado como na API) e um HttpContext que guarda o corpo
/// da resposta na memória, para os testes lerem o que a API escreveria.
/// </summary>
internal static class HttpHarness
{
    public static ServiceProvider Services()
        => new ServiceCollection()
            .AddLogging()
            .AddZelafyProblemDetails()
            .BuildServiceProvider();

    public static DefaultHttpContext NewContext(IServiceProvider services, string method = "GET", string path = "/")
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        return context;
    }

    /// <summary>O corpo JSON da resposta, ou null quando não foi escrito nada.</summary>
    public static JsonElement? BodyOf(HttpContext context)
    {
        var body = (MemoryStream)context.Response.Body;
        if (body.Length == 0)
        {
            return null;
        }

        body.Position = 0;
        return JsonDocument.Parse(body).RootElement.Clone();
    }
}
