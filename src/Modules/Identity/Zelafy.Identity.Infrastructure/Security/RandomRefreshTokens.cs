using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Zelafy.Identity.Application.Abstractions;

namespace Zelafy.Identity.Infrastructure.Security;

/// <summary>
/// O refresh token são 256 bits aleatórios (texto seguro para cookie); o banco guarda só o SHA-256 dele. Com essa
/// entropia, um resumo simples basta: não há o que adivinhar.
/// </summary>
internal sealed class RandomRefreshTokens : IRefreshTokens
{
    private const int TokenBytes = 32;

    public IssuedRefreshToken New()
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        return new IssuedRefreshToken(token, Hash(token));
    }

    public string Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
