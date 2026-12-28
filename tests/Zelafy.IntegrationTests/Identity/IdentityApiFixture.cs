using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Identity;

/// <summary>
/// A API inteira sobre um PostgreSQL de verdade: transação real (sem o NoOpAtomicWork dos outros testes), migrations
/// pela partida e o remetente capturado no lugar do SMS.
/// </summary>
internal sealed class IdentityApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? settings = null) : ApiFactory
{
    public CapturingOtpSender Sender { get; } = new();

    public CapturingTextSender Texts { get; } = new();

    protected override IReadOnlyDictionary<string, string?> ExtraSettings { get; } = settings ?? new Dictionary<string, string?>();

    protected override string PostgresConnectionString => connectionString;

    protected override bool UseFakeAtomicWork => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Postgres:MigrateOnStart", "true");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOtpSender>();
            services.AddSingleton<IOtpSender>(Sender);
            services.RemoveAll<ITextSender>();
            services.AddSingleton<ITextSender>(Texts);
        });
    }
}

/// <summary>Um banco novo e a API em cima dele, por classe de testes. Os testes se isolam por celular novo.</summary>
public class IdentityApiFixture : IAsyncLifetime
{
    internal TestDatabase Database { get; private set; } = null!;

    internal IdentityApiFactory Factory { get; private set; } = null!;

    /// <summary>Configuração que a classe de testes troca (por exemplo, os tetos de SMS); nula deixa valer a de teste padrão.</summary>
    protected virtual IReadOnlyDictionary<string, string?>? Settings => null;

    public virtual async Task InitializeAsync()
    {
        Database = await TestDatabase.Create();
        Factory = new IdentityApiFactory(Database.ConnectionString, Settings);
        _ = Factory.Server; // sobe a API e roda a migration da partida
    }

    public virtual async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}

/// <summary>
/// Um "navegador" mínimo: o cookie do refresh token é Secure e o servidor de teste fala http, então o cookie é
/// lido do Set-Cookie e reenviado à mão, exatamente como o navegador faria sobre https.
/// </summary>
internal sealed class LoginClient(HttpClient http)
{
    public const string CookieName = "zelafy_refresh";

    public string? RefreshCookie { get; set; }

    public static LoginClient For(IdentityApiFactory factory)
        => new(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false }));

    public Task<HttpResponseMessage> RequestCode(string phone) => Post("/api/auth/code", new { phone });

    public async Task<HttpResponseMessage> Verify(string phone, string code)
    {
        var response = await Post("/api/auth/code/verify", new { phone, code });
        Remember(response);
        return response;
    }

    /// <summary>Entra só com o celular, sem código (a rota só existe onde a configuração a liga).</summary>
    public async Task<HttpResponseMessage> EnterDirectly(string phone)
    {
        var response = await Post("/api/auth/direct", new { phone });
        Remember(response);
        return response;
    }

    public async Task<HttpResponseMessage> Refresh()
    {
        var response = await Post("/api/auth/refresh", body: null);
        Remember(response);
        return response;
    }

    public async Task<HttpResponseMessage> Logout()
    {
        var response = await Post("/api/auth/logout", body: null);
        Remember(response);
        return response;
    }

    public async Task<HttpResponseMessage> Me(string? bearer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (bearer is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        }

        return await http.SendAsync(request);
    }

    /// <summary>Conclui o cadastro de quem está logado: o corpo é o que o front-end mandaria.</summary>
    public Task<HttpResponseMessage> Profile(string? bearer, object? body) => Post("/api/auth/profile", body, bearer);

    /// <summary>Troca o nome de quem está logado: o corpo é o que o front-end mandaria.</summary>
    public Task<HttpResponseMessage> UpdateProfile(string? bearer, object? body) => Send(HttpMethod.Patch, "/api/auth/me", body, bearer);

    /// <summary>O perfil de profissional de quem está logado.</summary>
    public Task<HttpResponseMessage> GetProfessionalProfile(string? bearer)
        => Send(HttpMethod.Get, "/api/marketplace/professional-profile", body: null, bearer);

    /// <summary>Salva o passo 1 do "Atender pelo Zelafy" de quem está logado: o corpo é o que o front-end mandaria.</summary>
    public Task<HttpResponseMessage> SaveProfessionalProfile(string? bearer, object? body)
        => Send(HttpMethod.Put, "/api/marketplace/professional-profile", body, bearer);

    /// <summary>Envia a foto de um documento de quem está logado, como o formulário do navegador: um campo "file" em multipart.</summary>
    public Task<HttpResponseMessage> UploadDocument(
        string? bearer,
        string type,
        byte[] bytes,
        string fileName = "foto.jpg",
        string contentType = "image/jpeg",
        string field = "file")
        => Upload($"/api/marketplace/professional-profile/documents/{type}", bearer, bytes, fileName, contentType, field);

    /// <summary>Põe (ou troca) a foto de perfil de quem está logado, já recortada, como a tela manda.</summary>
    public Task<HttpResponseMessage> UploadPhoto(string? bearer, byte[] bytes, string field = "file")
        => Upload("/api/profile/photo", bearer, bytes, "foto.jpg", "image/jpeg", field);

    /// <summary>Envia um pedido como a tela: o campo "order" em JSON e as fotos no campo "photos".</summary>
    public async Task<HttpResponseMessage> SubmitOrder(string? bearer, object order, params byte[][] photos)
    {
        using var form = new MultipartFormDataContent { { new StringContent(System.Text.Json.JsonSerializer.Serialize(order)), "order" } };
        foreach (var photo in photos)
        {
            form.Add(new ByteArrayContent(photo), "photos", "foto.jpg");
        }

        return await SendForm(HttpMethod.Post, "/api/marketplace/orders", bearer, form);
    }

    private async Task<HttpResponseMessage> Upload(string path, string? bearer, byte[] bytes, string fileName, string contentType, string field)
    {
        using var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { part, field, fileName } };
        return await SendForm(HttpMethod.Put, path, bearer, form);
    }

    private async Task<HttpResponseMessage> SendForm(HttpMethod method, string path, string? bearer, MultipartFormDataContent form)
    {
        using var request = new HttpRequestMessage(method, path) { Content = form };
        if (bearer is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        }

        return await http.SendAsync(request);
    }

    /// <summary>Tira a foto de um documento de quem está logado.</summary>
    public Task<HttpResponseMessage> RemoveDocument(string? bearer, string type)
        => Send(HttpMethod.Delete, $"/api/marketplace/professional-profile/documents/{type}", body: null, bearer);

    /// <summary>Manda os documentos de quem está logado para análise.</summary>
    public Task<HttpResponseMessage> SubmitVerification(string? bearer)
        => Send(HttpMethod.Post, "/api/marketplace/professional-profile/verification", body: null, bearer);

    public Task<HttpResponseMessage> Post(string path, object? body, string? bearer = null) => Send(HttpMethod.Post, path, body, bearer);

    public Task<HttpResponseMessage> Get(string path, string? bearer = null) => Send(HttpMethod.Get, path, body: null, bearer);

    public Task<HttpResponseMessage> Put(string path, object? body, string? bearer = null) => Send(HttpMethod.Put, path, body, bearer);

    public Task<HttpResponseMessage> Delete(string path, string? bearer = null) => Send(HttpMethod.Delete, path, body: null, bearer);

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, string? bearer)
    {
        using var request = new HttpRequestMessage(method, path);
        if (bearer is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (RefreshCookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", $"{CookieName}={RefreshCookie}");
        }

        return await http.SendAsync(request);
    }

    /// <summary>A linha Set-Cookie do refresh token, se a resposta trouxe uma.</summary>
    public static SetCookieHeaderValue? RefreshSetCookie(HttpResponseMessage response)
        => response.Headers.TryGetValues("Set-Cookie", out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList()).FirstOrDefault(cookie => cookie.Name.Value == CookieName)
            : null;

    private void Remember(HttpResponseMessage response)
    {
        var cookie = RefreshSetCookie(response);
        if (cookie is null)
        {
            return;
        }

        var expired = cookie.Expires is { } at && at <= DateTimeOffset.UtcNow;
        RefreshCookie = expired || string.IsNullOrEmpty(cookie.Value.Value) ? null : cookie.Value.Value;
    }

    /// <summary>Faz o login completo e devolve o token de acesso.</summary>
    public async Task<string> LogIn(IdentityApiFactory factory, (string Formatted, string E164) phone)
    {
        (await RequestCode(phone.Formatted)).StatusCode.Should().Be(HttpStatusCode.OK);
        var verified = await Verify(phone.Formatted, factory.Sender.LastCodeFor(phone.E164));
        verified.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await verified.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("accessToken").GetString()!;
    }
}

/// <summary>A leitura do corpo JSON das respostas e do código estável dos erros, igual para os testes da API.</summary>
internal static class ApiJson
{
    public static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    public static string Code(JsonElement problem) => problem.GetProperty("code").GetString()!;
}
