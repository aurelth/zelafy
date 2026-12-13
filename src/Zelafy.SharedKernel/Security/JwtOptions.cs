using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Zelafy.SharedKernel.Security;

/// <summary>
/// O JWT de acesso, na seção "Jwt". Quem assina (o módulo Identity) e quem valida (a API) leem os mesmos valores
/// daqui. A chave vem só de variável de ambiente (<c>Jwt__SigningKey</c>) ou de user-secrets, nunca de arquivo
/// versionado.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "zelafy";

    public string Audience { get; set; } = "zelafy-app";

    /// <summary>A chave HMAC em base64, com pelo menos 32 bytes.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Os bytes da chave. Só vale depois de a configuração passar pela validação da partida.</summary>
    public byte[] KeyBytes()
        => SecretKeys.Decode(SigningKey)
           ?? throw new InvalidOperationException("Jwt:SigningKey não é uma chave válida.");
}

internal sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    internal static readonly TimeSpan MaximumAccessTokenLifetime = TimeSpan.FromHours(1);

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add("Jwt:Issuer não pode ficar em branco.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add("Jwt:Audience não pode ficar em branco.");
        }

        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            failures.Add(
                "Jwt:SigningKey não foi informada. Defina a variável de ambiente Jwt__SigningKey (ou use dotnet "
                + $"user-secrets) com uma chave aleatória de pelo menos {SecretKeys.MinimumBytes} bytes em base64.");
        }
        else if (SecretKeys.Decode(options.SigningKey) is null)
        {
            // O texto da chave não entra na mensagem, nem em parte.
            failures.Add($"Jwt:SigningKey deve ser uma chave em base64 com pelo menos {SecretKeys.MinimumBytes} bytes.");
        }

        if (options.AccessTokenLifetime <= TimeSpan.Zero || options.AccessTokenLifetime > MaximumAccessTokenLifetime)
        {
            failures.Add($"Jwt:AccessTokenLifetime deve ficar entre zero (exclusivo) e {MaximumAccessTokenLifetime}.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

public static class JwtServiceCollectionExtensions
{
    /// <summary>Registra a configuração do JWT, validada na partida. Chamar duas vezes (a API e o módulo) não duplica nada.</summary>
    public static IServiceCollection AddJwtOptions(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        if (services.Any(descriptor => descriptor.ImplementationType == typeof(JwtOptionsValidator)))
        {
            return services;
        }

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>());

        return services;
    }
}
