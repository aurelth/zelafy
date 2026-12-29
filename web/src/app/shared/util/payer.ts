/** Os dados de quem paga: as máscaras dos campos e a conferência antes de mandar. A API confere de novo. */

const digitsOf = (text: string, max: number): string => text.replace(/\D/g, '').slice(0, max);

/** "529.982.247-25", aos poucos. */
export function maskCpf(text: string): string {
  const digits = digitsOf(text, 11);
  const [a, b, c, check] = [
    digits.slice(0, 3),
    digits.slice(3, 6),
    digits.slice(6, 9),
    digits.slice(9),
  ];
  return [a, b, c].filter(Boolean).join('.') + (check ? `-${check}` : '');
}

/** Os dois últimos dígitos conferem com os nove primeiros. */
export function isCpf(text: string): boolean {
  const digits = Array.from(digitsOf(text, 12), Number);
  if (digits.length !== 11 || new Set(digits).size === 1) {
    return false;
  }
  const check = (length: number): number => {
    const sum = digits
      .slice(0, length)
      .reduce((total, digit, i) => total + digit * (length + 1 - i), 0);
    return ((sum * 10) % 11) % 10;
  };
  return check(9) === digits[9] && check(10) === digits[10];
}

export const isEmail = (text: string): boolean =>
  /^[^\s@<>]+@[^\s@<>]+\.[^\s@<>]+$/.test(text.trim());

/** "5555 0000 1111 2222". */
export const maskCardNumber = (text: string): string =>
  digitsOf(text, 19).replace(/(\d{4})(?=\d)/g, '$1 ');

/** De 13 a 19 números; se o cartão existe, quem diz é o banco. */
export const isCardNumber = (text: string): boolean => /^\d{13,19}$/.test(text.replace(/ /g, ''));

/** "08/31". */
export const maskExpiry = (text: string): string =>
  digitsOf(text, 4).replace(/(\d{2})(?=\d)/, '$1/');

/** Um mês que existe e que ainda não passou. */
export function isExpiry(text: string, today: string): boolean {
  const [month, year] = text.split('/');
  return (
    /^\d{2}\/\d{2}$/.test(text) &&
    Number(month) >= 1 &&
    Number(month) <= 12 &&
    `20${year}-${month}` >= today.slice(0, 7)
  );
}

export const maskSecurityCode = (text: string): string => digitsOf(text, 4);
