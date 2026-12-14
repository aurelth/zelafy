/** Celular brasileiro: DDD (2) + 9 dígitos. */
export const PHONE_DIGITS = 11;

/**
 * Só os dígitos do celular, sem o 55 do país. A regra espelha a do servidor (PhoneNumber.Create): o 55 só
 * sai quando o número tem 13 dígitos; com 11 ou 12 ele pode ser o DDD de Santa Maria e região (55).
 */
export function phoneDigits(input: string): string {
  let digits = input.replace(/\D/g, '');
  if (digits.length === PHONE_DIGITS + 2 && digits.startsWith('55')) {
    digits = digits.slice(2);
  }
  return digits.slice(0, PHONE_DIGITS);
}

/** (47) 99999-9999, aos poucos: o que a pessoa já digitou fica formatado, sem preencher o que falta. */
export function formatPhone(input: string): string {
  const digits = phoneDigits(input);
  if (digits.length > 7) {
    return `(${digits.slice(0, 2)}) ${digits.slice(2, 7)}-${digits.slice(7)}`;
  }
  if (digits.length > 2) {
    return `(${digits.slice(0, 2)}) ${digits.slice(2)}`;
  }
  return digits.length > 0 ? `(${digits}` : '';
}

/** O celular está completo: 11 dígitos e o nono dígito (o 9 depois do DDD). */
export function isMobilePhone(input: string): boolean {
  const digits = phoneDigits(input);
  return digits.length === PHONE_DIGITS && digits[2] === '9';
}

/** O mesmo formato que a API devolve em `maskedPhone`: (47) 9****-1234. */
export function maskPhone(input: string): string {
  const digits = phoneDigits(input);
  return `(${digits.slice(0, 2)}) 9****-${digits.slice(-4)}`;
}
