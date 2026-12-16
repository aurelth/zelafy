namespace Zelafy.Api.Http;

/// <summary>Respostas com dados da própria pessoa (tokens, estados de login, perfil) nunca ficam em cache de navegador nem de proxy.</summary>
internal static class NoStoreFilter
{
    public static async ValueTask<object?> Apply(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        context.HttpContext.Response.Headers.CacheControl = "no-store";
        return await next(context);
    }
}
