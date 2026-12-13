using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.VerifyLoginCode;

namespace Zelafy.Api.Endpoints.Auth;

/// <summary>O corpo da resposta ao pedir um código: o celular mascarado e quando dá para pedir outro.</summary>
internal sealed record CodeSentResponse(string MaskedPhone, int ResendAfterSeconds);

/// <summary>
/// O que o front-end guarda em memória. O refresh token não está aqui de propósito: ele só viaja no cookie HttpOnly.
/// </summary>
internal sealed record AccessTokenResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt);

internal sealed record LoginResponse(Guid UserId, bool IsNewUser, string AccessToken, DateTimeOffset AccessTokenExpiresAt);

/// <summary>Traduz o resultado de cada caso de uso na resposta HTTP, incluindo o cookie do refresh token.</summary>
internal static class AuthResponses
{
    public static IResult ForCodeRequest(LoginCodeRequest request) => request.Status switch
    {
        LoginCodeRequestStatus.Sent => Results.Ok(new CodeSentResponse(request.MaskedPhone, request.RetryAfterSeconds)),
        LoginCodeRequestStatus.WaitToResend => AuthProblems.ForWaitToResend(request.RetryAfterSeconds),
        LoginCodeRequestStatus.TooManyRequests => AuthProblems.ForTooManyRequests(request.RetryAfterSeconds),
        LoginCodeRequestStatus.Locked => AuthProblems.ForLocked(request.RetryAfterSeconds),
        _ => throw new InvalidOperationException($"Status de pedido de código sem tratamento: {request.Status}."),
    };

    public static IResult ForVerification(LoginCodeVerification verification, HttpResponse response)
    {
        switch (verification.Status)
        {
            case LoginCodeVerificationStatus.Accepted:
                var session = verification.Session!;
                RefreshCookie.Write(response, session.Tokens.RefreshToken, session.Tokens.RefreshTokenExpiresAt);
                return Results.Ok(new LoginResponse(
                    session.UserId,
                    session.IsNewUser,
                    session.Tokens.AccessToken,
                    session.Tokens.AccessTokenExpiresAt));
            case LoginCodeVerificationStatus.Rejected:
                return AuthProblems.ForCodeRejected(verification.AttemptsLeft);
            case LoginCodeVerificationStatus.Expired:
                return AuthProblems.ForCodeExpired();
            case LoginCodeVerificationStatus.Locked:
                return AuthProblems.ForLocked(verification.RetryAfterSeconds);
            default:
                throw new InvalidOperationException($"Status de confirmação sem tratamento: {verification.Status}.");
        }
    }

    public static IResult ForRefresh(SessionRefresh refresh, HttpResponse response)
    {
        if (refresh.Status != SessionRefreshStatus.Refreshed)
        {
            // O token não vale mais: o cookie também não deve ficar no navegador.
            RefreshCookie.Clear(response);
            return AuthProblems.ForSessionInvalid();
        }

        var tokens = refresh.Tokens!;
        RefreshCookie.Write(response, tokens.RefreshToken, tokens.RefreshTokenExpiresAt);
        return Results.Ok(new AccessTokenResponse(tokens.AccessToken, tokens.AccessTokenExpiresAt));
    }
}
