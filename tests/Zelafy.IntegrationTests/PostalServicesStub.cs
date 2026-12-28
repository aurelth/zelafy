using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Zelafy.IntegrationTests;

/// <summary>
/// A BrasilAPI e o ViaCEP de mentira da API de teste, no lugar do manipulador primário do cliente HTTP: o resto (registro,
/// endereços, leitura do JSON) é o de verdade. Conhece três CEPs, pela BrasilAPI; os demais não existem.
/// </summary>
internal sealed class PostalServicesStub : HttpMessageHandler
{
    private static readonly Dictionary<string, string> Known = new()
    {
        ["89010100"] = """{"cep":"89010100","state":"SC","city":"Blumenau","neighborhood":"Centro","street":"Rua de Teste"}""",
        ["89801000"] = """{"cep":"89801000","state":"SC","city":"Chapecó","neighborhood":"","street":""}""",
        ["88220000"] = """{"cep":"88220000","state":"SC","city":"Itapema","neighborhood":"","street":""}""",
    };

    public ConcurrentQueue<Uri> Asked { get; } = new();

    public bool Down { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked.Enqueue(request.RequestUri!);
        if (Down)
        {
            throw new HttpRequestException("fora do ar");
        }

        if (request.RequestUri!.Host == "viacep.com.br")
        {
            return Task.FromResult(Answer(HttpStatusCode.OK, """{"erro":"true"}"""));
        }

        return Task.FromResult(Known.TryGetValue(request.RequestUri.Segments[^1], out var body)
            ? Answer(HttpStatusCode.OK, body)
            : Answer(HttpStatusCode.NotFound, "{}"));
    }

    private static HttpResponseMessage Answer(HttpStatusCode status, string body)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
