using System.Text.RegularExpressions;

namespace Zelafy.Marketplace.Domain;

/// <summary>
/// Acha telefone, e-mail, rede social ou link num texto que a outra parte vai ler: até o pagamento, ninguém passa contato a
/// ninguém. É uma cerca contra o caso comum, não contra quem escreve o número por extenso. A tela usa a mesma regra
/// (<c>contact-details.ts</c>): as duas mudam juntas.
/// </summary>
internal static partial class ContactDetails
{
    public static bool AreIn(string text) => Phone().IsMatch(text) || Address().IsMatch(text);

    // Oito números em dois grupos de quatro, com ou sem o 9, o DDD e o 55. Um CEP, uma data e "12000 BTUs" não têm essa forma.
    [GeneratedRegex(@"(?<![0-9])(?:\+?55[\s.\-]*)?(?:\(?0?[0-9]{2}\)?[\s.\-]*)?(?:9[\s.\-]*)?[0-9]{4}[\s.\-]*[0-9]{4}(?![0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex Phone();

    [GeneratedRegex(@"@[a-z0-9_]|https?:|www\.|[a-z0-9]\.(?:com|net|org|app)\b|wa\.me", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Address();
}
