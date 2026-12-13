namespace Zelafy.Api.Endpoints.Auth;

/// <summary>
/// O refresh token vive só neste cookie: o JavaScript da página nunca o vê (HttpOnly), ele só viaja por HTTPS
/// (Secure), nunca em requisição vinda de outro site (SameSite=Strict, a defesa contra CSRF) e só para as rotas
/// de autenticação (Path), que são as únicas que precisam dele.
/// </summary>
internal static class RefreshCookie
{
    public const string Name = "zelafy_refresh";
    public const string Path = "/api/auth";

    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Cookies.TryGetValue(Name, out var token) && !string.IsNullOrWhiteSpace(token) ? token : null;
    }

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Append(Name, token, Options(expiresAt));
    }

    /// <summary>Apaga o cookie. Precisa repetir o Path e os atributos, senão o navegador não reconhece o mesmo cookie.</summary>
    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Delete(Name, Options(expiresAt: null));
    }

    private static CookieOptions Options(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true,
    };
}
