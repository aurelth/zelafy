namespace Zelafy.SharedKernel.Security;

/// <summary>
/// As chaves secretas do sistema (assinatura do JWT, resumo do código de login) vêm da configuração como texto em
/// base64, geradas por um gerador aleatório. Aqui fica a única regra de como ler e de quanto uma chave precisa ter.
/// </summary>
public static class SecretKeys
{
    /// <summary>256 bits: o mínimo que o HMAC-SHA256 pede para valer o que promete.</summary>
    public const int MinimumBytes = 32;

    /// <summary>
    /// Os bytes da chave, ou nulo se o texto não for base64 ou tiver menos de <see cref="MinimumBytes"/> bytes.
    /// Nunca repete o texto recebido.
    /// </summary>
    public static byte[]? Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var buffer = new byte[(value.Length * 3 / 4) + 3];
        if (!Convert.TryFromBase64String(value, buffer, out var written) || written < MinimumBytes)
        {
            return null;
        }

        return buffer[..written];
    }
}
