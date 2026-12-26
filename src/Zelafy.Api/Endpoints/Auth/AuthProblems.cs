using Zelafy.Api.Http;

namespace Zelafy.Api.Endpoints.Auth;

/// <summary>
/// As respostas de erro do login que são estados normais do negócio. Os códigos são o contrato com o front-end:
/// a tela decide pelo código, nunca pelo texto.
/// </summary>
internal static class AuthProblems
{
    public const string WaitToResend = "identity.code.wait_to_resend";
    public const string TooManyRequests = "identity.code.too_many_requests";
    public const string Locked = "identity.login.locked";
    public const string CodeRejected = "identity.code.rejected";
    public const string CodeExpired = "identity.code.expired";
    public const string CodeRequired = "identity.login.code_required";
    public const string SessionInvalid = "identity.session.invalid";
    public const string SmsLimitReached = "identity.sms.limit_reached";
    public const string SmsBusy = "identity.sms.busy";

    public static IResult ForWaitToResend(int retryAfterSeconds)
        => new ProblemHttpResult(
            StatusCodes.Status429TooManyRequests,
            WaitToResend,
            "Já enviamos um código. Espere um pouco para pedir outro.",
            retryAfterSeconds);

    public static IResult ForTooManyRequests(int retryAfterSeconds)
        => new ProblemHttpResult(
            StatusCodes.Status429TooManyRequests,
            TooManyRequests,
            "Você pediu códigos demais. Tente de novo mais tarde.",
            retryAfterSeconds);

    public static IResult ForLocked(int retryAfterSeconds)
        => new ProblemHttpResult(
            StatusCodes.Status429TooManyRequests,
            Locked,
            "Muitas tentativas erradas. Tente de novo mais tarde.",
            retryAfterSeconds);

    // Os dois são do sistema, não de quem pediu: 503, não 429 (o cliente não passou de limite nenhum). A tela os trata
    // como a falha ao enviar, que já existe; o tempo de espera vai no cabeçalho e no campo, como nos demais.
    public static IResult ForSmsLimitReached(int retryAfterSeconds)
        => new ProblemHttpResult(
            StatusCodes.Status503ServiceUnavailable,
            SmsLimitReached,
            "O envio de códigos está indisponível por enquanto. Tente de novo mais tarde.",
            retryAfterSeconds);

    public static IResult ForSmsBusy(int retryAfterSeconds)
        => new ProblemHttpResult(
            StatusCodes.Status503ServiceUnavailable,
            SmsBusy,
            "O envio de códigos está ocupado agora. Tente de novo em instantes.",
            retryAfterSeconds);

    public static IResult ForCodeRejected(int attemptsLeft)
        => new ProblemHttpResult(
            StatusCodes.Status400BadRequest,
            CodeRejected,
            "Código incorreto. Confira e tente de novo.",
            attemptsLeft: attemptsLeft);

    public static IResult ForCodeExpired()
        => new ProblemHttpResult(
            StatusCodes.Status400BadRequest,
            CodeExpired,
            "O código expirou. Peça um novo.");

    public static IResult ForCodeRequired()
        => new ProblemHttpResult(
            StatusCodes.Status409Conflict,
            CodeRequired,
            "Esta conta entra com o código enviado por SMS.");

    public static IResult ForSessionInvalid()
        => new ProblemHttpResult(
            StatusCodes.Status401Unauthorized,
            SessionInvalid,
            "A sessão não é mais válida. Entre de novo.");
}
