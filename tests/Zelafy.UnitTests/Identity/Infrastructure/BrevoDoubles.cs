using System.Net;
using System.Text;

namespace Zelafy.UnitTests.Identity.Infrastructure;

/// <summary>Um pedido que chegou ao "Brevo" de mentira, com o corpo já lido (o pedido é descartado depois do envio).</summary>
internal sealed record BrevoCall(
    HttpMethod Method,
    Uri Uri,
    IReadOnlyDictionary<string, string> Headers,
    string? ContentType,
    string Body);

/// <summary>
/// O Brevo de mentira: guarda cada pedido e responde o que o teste mandar (um status e um corpo, uma falha de rede
/// ou nunca). É o lugar onde o <see cref="HttpClient"/> do remetente termina.
/// </summary>
internal sealed class FakeBrevo : HttpMessageHandler
{
    private readonly List<BrevoCall> _calls = [];
    private Func<CancellationToken, Task<HttpResponseMessage>> _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));

    public IReadOnlyList<BrevoCall> Calls => _calls;

    public void Answer(HttpStatusCode status, string body)
        => _respond = _ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    public void Fail(Exception exception) => _respond = _ => Task.FromException<HttpResponseMessage>(exception);

    public void NeverAnswer()
        => _respond = async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created);
        };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(", ", header.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        _calls.Add(new BrevoCall(request.Method, request.RequestUri!, headers, request.Content?.Headers.ContentType?.MediaType, body));

        return await _respond(cancellationToken);
    }
}

/// <summary>A fábrica de clientes que devolve um cliente sobre o manipulador de mentira, como o registro real faria.</summary>
internal sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name)
    {
        Assert.Equal("brevo-sms", name);
        return new HttpClient(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.brevo.com/"),
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }
}
