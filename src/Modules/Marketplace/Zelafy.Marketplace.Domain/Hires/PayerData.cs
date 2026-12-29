using System.Net.Mail;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain.Hires;

/// <summary>O CPF e o e-mail que o provedor pede de quem paga, conferidos. O Zelafy não os guarda.</summary>
public static class PayerData
{
    public const int MaxEmailLength = 254;

    private const int CpfLength = 11;

    public static Result<Payer> Create(string? cpf, string? email)
    {
        var digits = new string([.. (cpf ?? string.Empty).Where(c => c is not ('.' or '-' or ' '))]);
        if (!IsCpf(digits))
        {
            return MarketplaceErrors.InvalidPayerCpf;
        }

        var address = email?.Trim() ?? string.Empty;
        return IsEmail(address) ? new Payer(digits, address) : MarketplaceErrors.InvalidPayerEmail;
    }

    private static bool IsCpf(string digits)
        => digits.Length == CpfLength
            && digits.All(char.IsAsciiDigit)
            && digits.Distinct().Count() > 1
            && CheckDigit(digits, 9) == digits[9]
            && CheckDigit(digits, 10) == digits[10];

    private static char CheckDigit(string digits, int length)
    {
        var sum = digits.Take(length).Select((digit, i) => (digit - '0') * (length + 1 - i)).Sum();
        var rest = sum * 10 % 11;
        return (char)('0' + (rest == 10 ? 0 : rest));
    }

    private static bool IsEmail(string address)
        => address.Length <= MaxEmailLength
            && !address.Any(char.IsWhiteSpace)
            && MailAddress.TryCreate(address, out var parsed)
            && parsed.Address == address
            && parsed.Host.Contains('.', StringComparison.Ordinal);
}
