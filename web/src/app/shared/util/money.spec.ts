import { formatMoney, maskMoney, moneyCents } from './money';

describe('money', () => {
  it('writes the reais as people read them', () => {
    expect(formatMoney(21_000)).toBe('R$ 210,00');
    expect(formatMoney(124_005)).toBe('R$ 1.240,05');
  });

  it.each([
    ['2', 'R$ 0,02'],
    ['R$ 0,021', 'R$ 0,21'],
    ['21000', 'R$ 210,00'],
    ['R$ 999.999,991', 'R$ 999.999,99'],
    ['abc', ''],
    ['R$ 0,0', ''],
    ['', ''],
  ])('masks "%s" as "%s", from the cents', (typed, shown) => {
    expect(maskMoney(typed)).toBe(shown);
  });

  it('reads the cents back', () => {
    expect(moneyCents('R$ 1.240,05')).toBe(124_005);
    expect(moneyCents('')).toBe(0);
  });
});
