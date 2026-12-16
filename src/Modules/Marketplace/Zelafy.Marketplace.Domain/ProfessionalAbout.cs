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
        => PlainText.Normalize(input, MaxLength) is { } value
            ? Result.Success(value)
            : Result.Failure<string>(MarketplaceErrors.InvalidAbout);
}
