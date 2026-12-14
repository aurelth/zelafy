using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Security;

namespace Zelafy.Identity.Infrastructure.Security;

/// <summary>
/// O JWT de acesso, assinado com HMAC-SHA256. Leva só o necessário: quem é (<c>sub</c>), os papéis (<c>role</c>, um por
/// papel), um identificador único (<c>jti</c>) e os prazos. Nenhum dado pessoal vai dentro dele (nem o nome): um JWT é
/// legível por quem o tiver.
/// </summary>
internal sealed class JwtAccessTokens : IAccessTokens
{
    private readonly JsonWebTokenHandler _handler = new();
    private readonly JwtOptions _options;
    private readonly SigningCredentials _credentials;

    public JwtAccessTokens(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        _credentials = new SigningCredentials(new SymmetricSecurityKey(_options.KeyBytes()), SecurityAlgorithms.HmacSha256);
    }

    public AccessToken Issue(User user, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);

        var expiresAt = now + _options.AccessTokenLifetime;

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString("D")),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                .. user.Roles.Select(role => new Claim(AccessTokenClaims.Role, role.Code())),
            ]),
            SigningCredentials = _credentials,
        };

        return new AccessToken(_handler.CreateToken(descriptor), expiresAt);
    }
}
