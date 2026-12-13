using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Security;

namespace Zelafy.Identity.Infrastructure.Security;

/// <summary>
/// O que a infraestrutura precisa do código de login além das regras (<c>OtpOptions</c>), na mesma seção
/// "Identity:Otp". A chave do resumo vem só de variável de ambiente (<c>Identity__Otp__HashKey</c>) ou de
/// user-secrets, nunca de arquivo versionado.
/// </summary>
internal sealed class OtpInfrastructureOptions
{
    public const string LogSender = "Log";

    /// <summary>A chave HMAC em base64, com pelo menos 32 bytes: sem ela, um vazamento do banco deixaria adivinhar os códigos offline.</summary>
    public string HashKey { get; set; } = string.Empty;

    /// <summary>
    /// Quem entrega o código: vazio (nenhum provedor, o envio falha) ou "Log" (escreve o código no log; só para
    /// desenvolvimento). Os provedores de SMS de verdade entram aqui quando forem escolhidos.
    /// </summary>
    public string Sender { get; set; } = string.Empty;

    public byte[] KeyBytes()
        => SecretKeys.Decode(HashKey)
           ?? throw new InvalidOperationException("Identity:Otp:HashKey não é uma chave válida.");
}

internal sealed class OtpInfrastructureOptionsValidator(IHostEnvironment environment) : IValidateOptions<OtpInfrastructureOptions>
{
    public ValidateOptionsResult Validate(string? name, OtpInfrastructureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.HashKey))
        {
            failures.Add(
                "Identity:Otp:HashKey não foi informada. Defina a variável de ambiente Identity__Otp__HashKey (ou use "
                + $"dotnet user-secrets) com uma chave aleatória de pelo menos {SecretKeys.MinimumBytes} bytes em base64.");
        }
        else if (SecretKeys.Decode(options.HashKey) is null)
        {
            // O texto da chave não entra na mensagem, nem em parte.
            failures.Add($"Identity:Otp:HashKey deve ser uma chave em base64 com pelo menos {SecretKeys.MinimumBytes} bytes.");
        }

        if (options.Sender.Length != 0 && !IsLogSender(options.Sender))
        {
            failures.Add($"Identity:Otp:Sender não conhece '{options.Sender}'. Valores aceitos: vazio ou '{OtpInfrastructureOptions.LogSender}'.");
        }
        else if (IsLogSender(options.Sender) && environment.IsProduction())
        {
            // Em produção o código no log daria entrada a quem lê o log.
            failures.Add($"Identity:Otp:Sender '{OtpInfrastructureOptions.LogSender}' não é permitido em produção.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    internal static bool IsLogSender(string sender)
        => string.Equals(sender, OtpInfrastructureOptions.LogSender, StringComparison.OrdinalIgnoreCase);
}
