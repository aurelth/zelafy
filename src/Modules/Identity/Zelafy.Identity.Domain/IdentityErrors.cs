using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>Os erros do módulo, com códigos estáveis: o front-end decide pelo código, nunca pelo texto.</summary>
public static class IdentityErrors
{
    public static readonly Error InvalidPhone =
        Error.Validation("identity.phone.invalid", "Informe um celular válido, com DDD.");

    public static readonly Error OtpSendFailed =
        Error.Failure("identity.otp.send_failed", "Não foi possível enviar o código agora. Tente de novo em instantes.");

    public static readonly Error SessionInvalid =
        Error.Unauthorized("identity.session.invalid", "A sessão não é mais válida. Entre de novo.");
}
