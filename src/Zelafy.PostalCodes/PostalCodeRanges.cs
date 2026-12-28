namespace Zelafy.PostalCodes;

/// <summary>
/// As faixas de CEP de cada estado, pelos três primeiros números (Correios). Servem para desconfiar de um serviço que
/// responde com o endereço de outro lugar: em 2026-12-28, o 99999-999, da faixa do Rio Grande do Sul, veio como uma
/// avenida do Paraná.
/// </summary>
internal static class PostalCodeRanges
{
    private static readonly (int First, int Last, string State)[] Ranges =
    [
        (10, 199, "SP"), (200, 289, "RJ"), (290, 299, "ES"), (300, 399, "MG"), (400, 489, "BA"), (490, 499, "SE"),
        (500, 569, "PE"), (570, 579, "AL"), (580, 589, "PB"), (590, 599, "RN"), (600, 639, "CE"), (640, 649, "PI"),
        (650, 659, "MA"), (660, 688, "PA"), (689, 689, "AP"), (690, 692, "AM"), (693, 693, "RR"), (694, 698, "AM"),
        (699, 699, "AC"), (700, 727, "DF"), (728, 729, "GO"), (730, 736, "DF"), (737, 767, "GO"), (768, 769, "RO"),
        (770, 779, "TO"), (780, 788, "MT"), (790, 799, "MS"), (800, 879, "PR"), (880, 899, "SC"), (900, 999, "RS"),
    ];

    /// <summary>Se o CEP pode ser daquele estado. Um CEP fora de todas as faixas não desmente ninguém.</summary>
    public static bool CanBeIn(string postalCode, string state)
    {
        var prefix = int.Parse(postalCode.AsSpan(0, 3), System.Globalization.CultureInfo.InvariantCulture);
        var known = Ranges.FirstOrDefault(range => prefix >= range.First && prefix <= range.Last).State;
        return known is null || known == state;
    }
}
