using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Zelafy.Api.Endpoints.Auth;
using Zelafy.SharedKernel.Security;

namespace Zelafy.Api.Hosting;

internal static class AuthenticationExtensions
{
    // Tolerância para a diferença entre os relógios; curta, porque o token de acesso já vale só 15 minutos.
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Valida o token de acesso (Bearer): assinatura HS256 com a chave configurada, emissor, destinatário e prazo.
    /// Nenhum valor tem padrão inseguro: sem a chave, a API não sobe (a validação de <see cref="JwtOptions"/>).
    /// </summary>
    public static IServiceCollection AddZelafyAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddJwtOptions(configuration);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.Admin, policy => policy.RequireRole(AccessTokenRoles.Admin));

        // As opções do Bearer dependem da configuração do JWT, que só existe depois de montado o contêiner.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var settings = jwt.Value;

                // Sem isto o ASP.NET renomeia "sub" para um nome longo de claim e a API deixaria de achar o id do usuário.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(settings.KeyBytes()),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RequireSignedTokens = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = ClockSkew,
                    NameClaimType = AuthEndpoints.SubjectClaim,
                    RoleClaimType = AccessTokenClaims.Role,
                };
            });

        return services;
    }
}
