import { feeCents } from './hire-fee';

/** Os mesmos casos do servidor (HireRulesTests): as duas contas mudam juntas. */
describe('feeCents', () => {
  it.each([
    [21_000, 1_000, 2_100],
    [1_005, 1_000, 101],
    [1_004, 1_000, 100],
    [0, 1_000, 0],
    [21_000, 0, 0],
    [99_999_999, 5_000, 50_000_000],
  ])('of %i at %i is %i', (amount, basisPoints, fee) => {
    expect(feeCents(amount, basisPoints)).toBe(fee);
  });
});
