using System.Text;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// O texto "Sobre você": opcional, até 300 caracteres, só texto (quebra de linha vale; os demais caracteres de controle
/// não). É guardado normalizado: acento em forma composta (NFC), quebras de linha como "\n" e sem sobras nas pontas.
/// Quem não escreveu nada fica com o texto vazio, nunca nulo. Os 300 contam em caracteres do texto como o navegador os
/// conta (<c>value.length</c>), para o contador da tela e o servidor concordarem.
/// </summary>
public static class ProfessionalAbout
{
    public const int MaxLength = 300;

    public static Result<string> Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Result.Success(string.Empty);
        }

        string composed;
        try
        {
            composed = input.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Texto que não é Unicode válido (por exemplo, metade de um par substituto).
            return Result.Failure<string>(MarketplaceErrors.InvalidAbout);
        }

        var value = composed.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();

        return value.Length <= MaxLength && value.All(c => c == '\n' || !char.IsControl(c))
            ? Result.Success(value)
            : Result.Failure<string>(MarketplaceErrors.InvalidAbout);
    }
}
