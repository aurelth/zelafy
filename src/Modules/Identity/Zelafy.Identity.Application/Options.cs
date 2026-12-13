using Microsoft.Extensions.Options;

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
}

public sealed class SessionOptions
{
    public const string SectionName = "Identity:Session";

    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(7);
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
