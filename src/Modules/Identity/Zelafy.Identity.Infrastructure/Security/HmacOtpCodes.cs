using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;

namespace Zelafy.Identity.Infrastructure.Security;

/// <summary>
/// O código é sorteado por um gerador criptográfico (sem viés) e guardado como HMAC-SHA256 ligado ao celular, com
/// uma chave que só o servidor tem. Um código de seis números tem um milhão de possibilidades: sem a chave, quem
/// lesse o banco não conseguiria testá-las offline.
/// </summary>
internal sealed class HmacOtpCodes(IOptions<OtpOptions> rules, IOptions<OtpInfrastructureOptions> infrastructure) : IOtpCodes
{
    private readonly byte[] _key = infrastructure.Value.KeyBytes();

    public string Generate()
    {
        var length = rules.Value.CodeLength;

        var possibilities = 1;
        for (var digit = 0; digit < length; digit++)
        {
            possibilities *= 10;
        }

        return RandomNumberGenerator.GetInt32(possibilities).ToString($"D{length}", CultureInfo.InvariantCulture);
    }

    public string Hash(PhoneNumber phone, string code)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(code);

        return Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{phone.E164}:{code}")));
    }
}
