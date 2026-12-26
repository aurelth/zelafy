using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>Os erros do módulo, com códigos estáveis: o front-end decide pelo código, nunca pelo texto.</summary>
public static class IdentityErrors
{
    public static readonly Error InvalidPhone =
        Error.Validation("identity.phone.invalid", "Informe um celular válido, com DDD.");

    public static readonly Error InvalidName =
        Error.Validation("identity.name.invalid", "Informe seu nome, com pelo menos 2 letras.");

    public static readonly Error InvalidRole =
        Error.Validation("identity.role.invalid", "Escolha como você quer começar.");

    public static readonly Error TermsNotAccepted =
        Error.Validation("identity.terms.not_accepted", "Para continuar, aceite os Termos de Uso e a Política de Privacidade.");

    public static readonly Error ProfileAlreadyCompleted =
        Error.Conflict("identity.profile.already_completed", "O cadastro já foi concluído.");

    public static readonly Error ProfileIncomplete =
        Error.Conflict("identity.profile.incomplete", "Conclua o cadastro antes de editar o perfil.");

    public static readonly Error OtpSendFailed =
        Error.Failure("identity.otp.send_failed", "Não foi possível enviar o código agora. Tente de novo em instantes.");

    public static readonly Error TextSendFailed =
        Error.Failure("identity.text.send_failed", "Não foi possível enviar a mensagem agora. Tente de novo em instantes.");

    public static readonly Error DirectLoginUnavailable =
        Error.NotFound("identity.direct_login.unavailable", "Entrar sem código não está disponível aqui.");

    public static readonly Error UserNotFound =
        Error.NotFound("identity.user.not_found", "Não encontramos essa pessoa.");

    public static readonly Error PhotoFormatInvalid =
        Error.Validation("identity.photo.format_invalid", "Essa foto não serve. Escolha outra, em JPG ou PNG.");

    public static readonly Error PhotoTooLarge =
        Error.Validation("identity.photo.too_large", "A foto ficou grande demais. Escolha outra.");

    public static readonly Error PhotoUnavailable =
        Error.NotFound("identity.photo.unavailable", "Não há foto de perfil para mostrar.");

    public static readonly Error SessionInvalid =
        Error.Unauthorized("identity.session.invalid", "A sessão não é mais válida. Entre de novo.");
}
