using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>
/// Celular brasileiro em E.164 (+55, DDD e nove dígitos). Só celular, porque o código de login vai por SMS.
/// Aceita o número com ou sem +55, espaços, parênteses e hífen.
/// </summary>
public sealed record PhoneNumber
{
    private PhoneNumber(string e164) => E164 = e164;

    public string E164 { get; }

    /// <summary>O número sem o miolo, para mostrar ao dono sem expor o resto: (47) 9****-1234.</summary>
    public string Masked => $"({E164[3..5]}) 9****-{E164[^4..]}";

    public static Result<PhoneNumber> Create(string? input)
    {
        var digits = new string((input ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

        if (digits.Length == 13 && digits.StartsWith("55", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        return IsBrazilianMobile(digits)
            ? Result.Success(new PhoneNumber("+55" + digits))
            : Result.Failure<PhoneNumber>(IdentityErrors.InvalidPhone);
    }

    // DDD de dois dígitos sem zero e celular começando em 9.
    private static bool IsBrazilianMobile(string digits)
        => digits.Length == 11 && digits[0] != '0' && digits[1] != '0' && digits[2] == '9';
}
