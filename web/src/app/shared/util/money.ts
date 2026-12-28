const reais = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

/** Quantos números cabem no campo de valor: até R$ 999.999,99. */
const MAX_DIGITS = 8;

/** "R$ 1.240,00", com um espaço comum no lugar do que o navegador usa. */
export const formatMoney = (cents: number): string => reais.format(cents / 100).replace(/\s/g, ' ');

/** Os centavos de um campo de valor ("R$ 210,00" são 21000); zero se não há número. */
export const moneyCents = (text: string): number =>
  Number(text.replace(/\D/g, '').replace(/^0+/, '').slice(0, MAX_DIGITS));

/** A máscara do campo de valor: os números entram pelos centavos, como na maquininha. Vazio sem nenhum. */
export function maskMoney(text: string): string {
  const cents = moneyCents(text);
  return cents > 0 ? formatMoney(cents) : '';
}
