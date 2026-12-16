using System.Text;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O nome do arquivo como a tela o mostra ("documento-frente.jpg"). É só rótulo: vem do navegador e não é de confiança,
/// então fica só o nome (sem pasta), sem caracteres de controle e com no máximo 100 caracteres; nunca entra no caminho
/// em que o arquivo é guardado.
/// </summary>
public static class DocumentFileName
{
    public const int MaxLength = 100;

    public const string Fallback = "foto";

    public static string Normalize(string? input)
    {
        var text = input ?? string.Empty;
        try
        {
            text = text.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            text = string.Empty;
        }

        // O Windows manda o caminho inteiro em alguns navegadores antigos: só vale o que vem depois da última barra.
        var name = text[(text.LastIndexOfAny(['/', '\\']) + 1)..];
        name = new string([.. name.Where(c => !char.IsControl(c))]).Trim();

        if (name.Length > MaxLength)
        {
            name = name[..MaxLength].TrimEnd();
        }

        return name.Length == 0 ? Fallback : name;
    }
}
