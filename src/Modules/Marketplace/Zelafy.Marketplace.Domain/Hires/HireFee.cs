namespace Zelafy.Marketplace.Domain.Hires;

/// <summary>
/// A taxa do Zelafy, em pontos-base (100 pontos são 1%). A tela faz a mesma conta (<c>hire-fee.ts</c>), para o profissional
/// ver quanto recebe enquanto digita o valor: as duas mudam juntas.
/// </summary>
public static class HireFee
{
    public const int MaxBasisPoints = 5_000;

    private const int Whole = 10_000;

    /// <summary>A taxa de um valor, em centavos; meio centavo sobe.</summary>
    public static int Of(int amountCents, int basisPoints)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amountCents);
        ArgumentOutOfRangeException.ThrowIfNegative(basisPoints);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(basisPoints, MaxBasisPoints);

        return (int)((((long)amountCents * basisPoints) + (Whole / 2)) / Whole);
    }
}
