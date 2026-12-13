using System.Net.Http.Json;
using System.Text.Json;

namespace Zelafy.IntegrationTests;

internal static class TestClient
{
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>Um identificador único por chamada, para o teste achar no log só os eventos da sua requisição.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    public static async Task<HttpResponseMessage> SendAs(
        this HttpClient client,
        HttpMethod method,
        string path,
        string correlationId,
        HttpContent? content = null,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.TryAddWithoutValidation(CorrelationHeader, correlationId);

        return await client.SendAsync(request, cancellationToken);
    }

    public static Task<HttpResponseMessage> GetAs(this HttpClient client, string path, string correlationId)
        => client.SendAs(HttpMethod.Get, path, correlationId);

    public static async Task<JsonElement> JsonBody(this HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>();

    public static string CorrelationIdOf(this HttpResponseMessage response)
        => response.Headers.GetValues(CorrelationHeader).Single();
}
