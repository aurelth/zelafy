using Microsoft.Extensions.Options;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Application;

/// <summary>
/// As regras do código de login. Os valores padrão são os iniciais do desenho aprovado do login (3 tentativas,
/// 60 s para reenviar, 3 pedidos por hora e pausa de 15 min); cada ambiente pode trocá-los pela configuração.
/// </summary>
public sealed class OtpOptions
{
    public const string SectionName = "Identity:Otp";

    public int CodeLength { get; set; } = 6;

    public TimeSpan CodeLifetime { get; set; } = TimeSpan.FromMinutes(5);

    public int MaxAttempts { get; set; } = 3;

    public TimeSpan ResendInterval { get; set; } = TimeSpan.FromSeconds(60);

    public int MaxRequestsPerHour { get; set; } = 3;

    public TimeSpan LockDuration { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// O teto de SMS de código de login de TODO o sistema na última hora (o limite por celular é o <see cref="MaxRequestsPerHour"/>).
    /// Protege o gasto do provedor contra quem pede códigos para muitos celulares; o valor é inicial e cada ambiente
    /// o ajusta pela configuração.
    /// </summary>
    public int MaxSmsPerHour { get; set; } = 20;

    /// <summary>O teto de SMS de código de login de todo o sistema nas últimas 24 horas. Tem de caber o da hora.</summary>
    public int MaxSmsPerDay { get; set; } = 50;
}

/// <summary>
/// Entrar só com o celular, sem código. É uma facilidade de teste, para o ambiente de desenvolvimento: qualquer pessoa
/// entra na conta de qualquer número. Desligada por padrão, e a partida a recusa fora dos ambientes de desenvolvimento.
/// </summary>
public sealed class DirectLoginOptions
{
    public const string SectionName = "Identity:DirectLogin";

    public bool Enabled { get; set; }
}

public sealed class SessionOptions
{
    public const string SectionName = "Identity:Session";

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(7);
}

/// <summary>
/// A versão dos Termos de Uso e da Política de Privacidade em vigor. Quem conclui o cadastro aceita esta versão, e ela
/// fica gravada com a data (LGPD). Troca-se por ambiente, pela configuração, quando os textos mudarem.
/// </summary>
public sealed class TermsOptions
{
    public const string SectionName = "Identity:Terms";

    public const int MaxVersionLength = User.MaxTermsVersionLength;

    public string Version { get; set; } = string.Empty;
}

internal sealed class OtpOptionsValidator : IValidateOptions<OtpOptions>
{
    public ValidateOptionsResult Validate(string? name, OtpOptions options)
    {
        var failures = new List<string>();

        Require(failures, options.CodeLength is >= 4 and <= 8, "Identity:Otp:CodeLength deve ficar entre 4 e 8.");
        Require(failures, options.CodeLifetime > TimeSpan.Zero, "Identity:Otp:CodeLifetime deve ser positivo.");
        Require(failures, options.MaxAttempts >= 1, "Identity:Otp:MaxAttempts deve ser pelo menos 1.");
        Require(failures, options.ResendInterval > TimeSpan.Zero, "Identity:Otp:ResendInterval deve ser positivo.");
        Require(failures, options.MaxRequestsPerHour >= 1, "Identity:Otp:MaxRequestsPerHour deve ser pelo menos 1.");
        Require(failures, options.LockDuration > TimeSpan.Zero, "Identity:Otp:LockDuration deve ser positivo.");
        Require(failures, options.MaxSmsPerHour >= 1, "Identity:Otp:MaxSmsPerHour deve ser pelo menos 1.");
        Require(
            failures,
            options.MaxSmsPerDay >= options.MaxSmsPerHour,
            "Identity:Otp:MaxSmsPerDay deve ser pelo menos o valor de Identity:Otp:MaxSmsPerHour.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void Require(List<string> failures, bool condition, string message)
    {
        if (!condition)
        {
            failures.Add(message);
        }
    }
}

internal sealed class SessionOptionsValidator : IValidateOptions<SessionOptions>
{
    public ValidateOptionsResult Validate(string? name, SessionOptions options)
        => options.RefreshTokenLifetime > TimeSpan.Zero
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Identity:Session:RefreshTokenLifetime deve ser positivo.");
}

internal sealed class TermsOptionsValidator : IValidateOptions<TermsOptions>
{
    public ValidateOptionsResult Validate(string? name, TermsOptions options)
    {
        var version = options.Version;

        // A versão vai ao banco e aos logs: só letras, números, ponto, hífen e sublinhado, para nunca carregar texto livre.
        return !string.IsNullOrEmpty(version)
               && version.Length <= TermsOptions.MaxVersionLength
               && version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Identity:Terms:Version é obrigatório: até {TermsOptions.MaxVersionLength} caracteres, só letras, números, ponto, hífen e sublinhado.");
    }
}
