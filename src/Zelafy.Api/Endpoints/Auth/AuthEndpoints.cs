using System.Security.Claims;
using Microsoft.Extensions.Options;
using Zelafy.Api.Hosting;
using Zelafy.Api.Http;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.CompleteProfile;
using Zelafy.Identity.Application.Features.DirectLogin;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.UpdateProfile;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.Api.Endpoints.Auth;

/// <summary>Login por código de celular. Endpoints finos: a regra está nos handlers do módulo Identity.</summary>
internal sealed class AuthEndpoints : IEndpointModule
{
    /// <summary>A claim "sub" do token de acesso: o id do usuário.</summary>
    internal const string SubjectClaim = UserClaims.Subject;

    public void Map(IEndpointRouteBuilder endpoints)
    {
        // Tokens e estados de login nunca podem ficar em cache de navegador nem de proxy. O limite de pedidos por
        // endereço vale para o grupo todo; as duas rotas mais sensíveis têm o seu, e a política da própria rota
        // substitui a do grupo (os contadores são separados).
        var auth = endpoints.MapGroup("/api/auth")
            .AddEndpointFilter(NoStoreFilter.Apply)
            .RequireRateLimiting(RateLimitPolicies.AuthGeneral);

        auth.MapPost("/code", RequestCode).RequireRateLimiting(RateLimitPolicies.AuthCode);
        auth.MapPost("/code/verify", VerifyCode).RequireRateLimiting(RateLimitPolicies.AuthVerify);
        auth.MapGet("/mode", Mode);
        auth.MapPost("/refresh", Refresh);
        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", CurrentUser).RequireAuthorization();
        auth.MapPatch("/me", UpdateProfile).RequireAuthorization();
        auth.MapPost("/profile", CompleteProfile).RequireAuthorization();

        // Entrar sem código: a rota só existe onde a configuração a liga (o ambiente de desenvolvimento).
        if (endpoints.ServiceProvider.GetRequiredService<IOptions<DirectLoginOptions>>().Value.Enabled)
        {
            auth.MapPost("/direct", EnterDirectly).RequireRateLimiting(RateLimitPolicies.AuthVerify);
        }
    }

    /// <summary>Como se entra neste ambiente: a tela de login pergunta antes de aparecer.</summary>
    private static IResult Mode(IOptions<DirectLoginOptions> directLogin)
        => Results.Ok(new LoginModeResponse(CodeRequired: !directLogin.Value.Enabled));

    private static async Task<IResult> EnterDirectly(
        DirectLoginBody body,
        ICommandDispatcher commands,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var result = await commands.Dispatch(new DirectLoginCommand(body.Phone ?? string.Empty), cancellationToken);
        return result.ToHttpResult(login => AuthResponses.ForDirectLogin(login, response));
    }

    private static async Task<IResult> RequestCode(
        RequestCodeBody body,
        ICommandDispatcher commands,
        ILogger<AuthEndpoints> logger,
        CancellationToken cancellationToken)
    {
        var result = await commands.Dispatch(new RequestLoginCodeCommand(body.Phone ?? string.Empty), cancellationToken);
        if (result.IsSuccess)
        {
            AuthLog.SmsCapacityRefusal(logger, result.Value.Status);
        }

        return result.ToHttpResult(AuthResponses.ForCodeRequest);
    }

    private static async Task<IResult> VerifyCode(
        VerifyCodeBody body,
        ICommandDispatcher commands,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var command = new VerifyLoginCodeCommand(body.Phone ?? string.Empty, body.Code ?? string.Empty);
        var result = await commands.Dispatch(command, cancellationToken);
        return result.ToHttpResult(verification => AuthResponses.ForVerification(verification, response));
    }

    private static async Task<IResult> Refresh(
        HttpRequest request,
        HttpResponse response,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        var token = RefreshCookie.Read(request);
        if (token is null)
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new RefreshSessionCommand(token), cancellationToken);
        return result.ToHttpResult(refresh => AuthResponses.ForRefresh(refresh, response));
    }

    private static async Task<IResult> Logout(
        HttpRequest request,
        HttpResponse response,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        var token = RefreshCookie.Read(request);
        RefreshCookie.Clear(response);

        // Sair sem sessão é um sucesso: o resultado que a pessoa quer (estar fora) já vale.
        if (token is null)
        {
            return Results.NoContent();
        }

        var result = await commands.Dispatch(new LogoutCommand(token), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> CurrentUser(
        ClaimsPrincipal user,
        IQueryDispatcher queries,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await queries.Dispatch(new GetCurrentUserQuery(userId), cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> CompleteProfile(
        ProfileBody body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        // Sem "acceptedTerms": true no corpo, o cadastro não conclui. A versão gravada é a da configuração do servidor.
        var command = new CompleteProfileCommand(userId, body.Name ?? string.Empty, body.Role ?? string.Empty, body.AcceptedTerms == true);
        var result = await commands.Dispatch(command, cancellationToken);
        return result.ToHttpResult(AuthResponses.ForCompletedProfile);
    }

    private static async Task<IResult> UpdateProfile(
        UpdateProfileBody body,
        ClaimsPrincipal user,
        ICommandDispatcher commands,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return AuthProblems.ForSessionInvalid();
        }

        var result = await commands.Dispatch(new UpdateProfileCommand(userId, body.Name ?? string.Empty), cancellationToken);
        return result.ToHttpResult();
    }

    internal sealed record RequestCodeBody(string? Phone);

    internal sealed record DirectLoginBody(string? Phone);

    internal sealed record VerifyCodeBody(string? Phone, string? Code);

    internal sealed record ProfileBody(string? Name, string? Role, bool? AcceptedTerms);

    internal sealed record UpdateProfileBody(string? Name);
}
