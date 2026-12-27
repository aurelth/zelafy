/** Os dígitos de um CEP. */
export const POSTAL_CODE_DIGITS = 8;

export const postalCodeDigits = (input: string): string =>
  input.replace(/\D/g, '').slice(0, POSTAL_CODE_DIGITS);

/** 89010-100, aos poucos: o que a pessoa já digitou fica formatado, sem preencher o que falta. */
export function formatPostalCode(input: string): string {
  const digits = postalCodeDigits(input);
  return digits.length > 5 ? `${digits.slice(0, 5)}-${digits.slice(5)}` : digits;
}
