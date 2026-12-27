import { formatPostalCode, postalCodeDigits } from './postal-code';

describe('postal code helpers', () => {
  it('keeps only the digits, at most eight', () => {
    expect(postalCodeDigits('89010-100')).toBe('89010100');
    expect(postalCodeDigits(' 89.010-100 999')).toBe('89010100');
    expect(postalCodeDigits('abc')).toBe('');
  });

  it.each([
    ['', ''],
    ['890', '890'],
    ['89010', '89010'],
    ['890101', '89010-1'],
    ['89010100', '89010-100'],
    ['89010-1009', '89010-100'],
  ])('formats %p as %p while the person types', (typed, shown) => {
    expect(formatPostalCode(typed)).toBe(shown);
  });
});
