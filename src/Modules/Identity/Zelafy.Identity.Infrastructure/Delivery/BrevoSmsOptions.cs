namespace Zelafy.Identity.Infrastructure.Delivery;

/// <summary>
/// A configuração do envio do código por SMS pelo Brevo, na seção "Identity:Otp:Brevo". A chave da API vem só de
/// variável de ambiente (<c>Identity__Otp__Brevo__ApiKey</c>) ou de user-secrets, nunca de arquivo versionado.
/// Só vale quando <c>Identity:Otp:Sender</c> é "Brevo"; com outro remetente nada daqui é lido nem validado.
/// </summary>
internal sealed class BrevoSmsOptions
{
    public const string DefaultSenderName = "Zelafy";

    /// <summary>O remetente alfanumérico do SMS tem no máximo 11 caracteres (limite da API do Brevo e das operadoras).</summary>
    public const int MaximumSenderNameLength = 11;

    public static readonly TimeSpan MinimumTimeout = TimeSpan.FromSeconds(1);

    public static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(60);

    /// <summary>A chave da API do Brevo.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>O nome que aparece como remetente do SMS: só letras e números, de 1 a 11 caracteres.</summary>
    public string SenderName { get; set; } = DefaultSenderName;

    /// <summary>
    /// Quanto o envio espera o Brevo responder. Passado o prazo o envio conta como falho (e o desafio é desfeito):
    /// não há repetição automática, porque repetir poderia gastar outro crédito e entregar dois códigos.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>A chave sem espaços nas pontas (um segredo colado costuma trazer um fim de linha).</summary>
    public string Key() => ApiKey.Trim();

    internal static void Validate(BrevoSmsOptions options, ICollection<string> failures)
    {
        var key = options.Key();

        if (key.Length == 0)
        {
            failures.Add(
                "Identity:Otp:Brevo:ApiKey não foi informada. Defina a variável de ambiente Identity__Otp__Brevo__ApiKey "
                + "(ou use dotnet user-secrets) com a chave da API do Brevo.");
        }
        else if (!key.All(IsKeyCharacter))
        {
            // O texto da chave não entra na mensagem, nem em parte. Só ASCII visível: um valor com quebra de linha
            // ou outro caractere de controle não pode ir para um cabeçalho HTTP.
            failures.Add("Identity:Otp:Brevo:ApiKey tem caracteres que uma chave da API não tem (só ASCII visível, sem espaços).");
        }

        if (!IsValidSenderName(options.SenderName))
        {
            failures.Add(
                $"Identity:Otp:Brevo:SenderName deve ter de 1 a {MaximumSenderNameLength} caracteres, só letras sem acento e números.");
        }

        if (options.Timeout < MinimumTimeout || options.Timeout > MaximumTimeout)
        {
            failures.Add(
                $"Identity:Otp:Brevo:Timeout deve ficar entre {MinimumTimeout.TotalSeconds:0} e {MaximumTimeout.TotalSeconds:0} segundos.");
        }
    }

    private static bool IsKeyCharacter(char character) => character is > ' ' and < '\u007f';

    private static bool IsValidSenderName(string name)
        => name.Length is >= 1 and <= MaximumSenderNameLength && name.All(char.IsAsciiLetterOrDigit);
}
