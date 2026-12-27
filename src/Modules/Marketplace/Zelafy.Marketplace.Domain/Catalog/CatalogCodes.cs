using System.Globalization;
using System.Text;

namespace Zelafy.Marketplace.Domain.Catalog;

/// <summary>
/// Os códigos estáveis do catálogo ("jardinagem", "jardinagem-corte-de-grama"): saem do nome na hora em que o item nasce
/// e não mudam mais, mesmo que o nome mude depois, porque os perfis (e os pedidos) guardam o código.
/// </summary>
public static class CatalogCodes
{
    /// <summary>O tamanho da parte que vem do nome.</summary>
    public const int MaxSlugLength = 60;

    /// <summary>O tamanho do código inteiro, com a categoria na frente e o número de desempate.</summary>
    public const int MaxLength = 130;

    /// <summary>
    /// O nome sem acento, em minúsculas, só com letras de a a z, números e hífens. Serve também para comparar nomes:
    /// "Jardinagem" e "jardinágem" são o mesmo.
    /// </summary>
    public static string SlugOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var slug = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c))
            {
                slug.Append(c);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var whole = slug.ToString();
        return (whole.Length > MaxSlugLength ? whole[..MaxSlugLength] : whole).Trim('-');
    }

    /// <summary>
    /// O código de um item novo: o que sai do nome ou, se já houver um igual (de um item que mudou de nome), o mesmo com
    /// "-2", "-3" e assim por diante. Um nome sem nenhuma letra de a a z vira "item".
    /// </summary>
    internal static string NewCode(string prefix, string name, IReadOnlyCollection<string> taken)
    {
        var slug = SlugOf(name) is { Length: > 0 } fromName ? fromName : "item";
        var code = prefix + slug;
        for (var number = 2; taken.Contains(code); number++)
        {
            code = $"{prefix}{slug}-{number}";
        }

        return code;
    }
}
