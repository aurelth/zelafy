/**
 * A taxa do Zelafy sobre um valor em centavos; `basisPoints` em centésimos de 1% (100 são 1%). É a mesma conta do servidor
 * (`HireFee`), com o meio centavo para cima: as duas mudam juntas.
 */
export const feeCents = (amountCents: number, basisPoints: number): number =>
  Math.floor((amountCents * basisPoints + 5_000) / 10_000);
