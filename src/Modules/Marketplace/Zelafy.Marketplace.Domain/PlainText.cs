using System.Text;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// A regra de texto livre do módulo (o "Sobre você", o motivo da recusa de documentos): só texto, com quebra de linha
/// mas sem os demais caracteres de controle, guardado normalizado e dentro de um tamanho. Os limites contam em
/// caracteres do texto como o navegador os conta (<c>value.length</c>), para o contador da tela e o servidor concordarem.
/// </summary>
internal static class PlainText
{
    /// <summary>
    /// O texto normalizado (acento em forma composta, quebras de linha como "\n", sem sobras nas pontas), vazio se veio
    /// em branco, ou nulo se não é texto válido ou passa de <paramref name="maxLength"/>.
    /// </summary>
    public static string? Normalize(string? input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        string composed;
        try
        {
            composed = input.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Texto que não é Unicode válido (por exemplo, metade de um par substituto).
            return null;
        }

        var value = composed.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();

        return value.Length <= maxLength && value.All(c => c == '\n' || !char.IsControl(c)) ? value : null;
    }

    /// <summary>
    /// Um texto de uma linha só (nome, pergunta, opção), com ao menos uma letra ou um número: os espaços repetidos viram
    /// um. Nulo se não é texto válido ou se, depois de normalizado, foge do tamanho.
    /// </summary>
    public static string? NormalizeLine(string? input, int minLength, int maxLength)
    {
        var value = Normalize(input, int.MaxValue);
        if (value is null || value.Contains('\n', StringComparison.Ordinal))
        {
            return null;
        }

        var line = string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return line.Length >= minLength && line.Length <= maxLength && line.Any(char.IsLetterOrDigit) ? line : null;
    }
}
