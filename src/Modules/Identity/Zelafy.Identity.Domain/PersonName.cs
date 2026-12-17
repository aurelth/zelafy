using System.Globalization;
using System.Text;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Identity.Domain;

/// <summary>
/// O nome como a pessoa quer ser chamada. Aceita letras de qualquer língua (com acento), espaço, hífen, apóstrofo e
/// ponto, com pelo menos duas letras e no máximo 80 caracteres. O texto é guardado normalizado: espaços repetidos
/// viram um só, sobras nas pontas saem e o acento vem em forma composta (NFC), para "José" ser sempre o mesmo texto.
/// </summary>
public sealed record PersonName
{
    public const int MinLetters = 2;

    public const int MaxLength = 80;

    private PersonName(string value) => Value = value;

    public string Value { get; }

    public static Result<PersonName> Create(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Result.Failure<PersonName>(IdentityErrors.InvalidName);
        }

        string composed;
        try
        {
            composed = input.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Texto que não é Unicode válido (por exemplo, metade de um par substituto).
            return Result.Failure<PersonName>(IdentityErrors.InvalidName);
        }

        var value = string.Join(' ', composed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        return value.Length <= MaxLength && value.All(IsAllowed) && value.Count(char.IsLetter) >= MinLetters
            ? Result.Success(new PersonName(value))
            : Result.Failure<PersonName>(IdentityErrors.InvalidName);
    }

    /// <summary>
    /// O nome curto, para telas em que o nome inteiro seria demais: o primeiro nome e a inicial do último ("Carlos
    /// de Souza" vira "Carlos S."). Quem tem um nome só fica com ele.
    /// </summary>
    public string ShortName()
    {
        var words = Value.Split(' ');
        for (var index = words.Length - 1; index >= 1; index--)
        {
            var letterAt = Array.FindIndex(words[index].ToCharArray(), char.IsLetter);
            if (letterAt >= 0)
            {
                var initial = StringInfo.GetNextTextElement(words[index], letterAt);
                return $"{words[0]} {initial.ToUpperInvariant()}.";
            }
        }

        return words[0];
    }

    // Marcas de acento soltas ficam de fora do teste de letras, mas precisam ser aceitas: há línguas em que o acento não
    // tem forma composta.
    private static bool IsAllowed(char c)
        => char.IsLetter(c)
           || c is ' ' or '-' or '\'' or '’' or '.'
           || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
}
