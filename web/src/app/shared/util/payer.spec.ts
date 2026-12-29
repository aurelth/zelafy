import {
  isCardNumber,
  isCpf,
  isEmail,
  isExpiry,
  maskCardNumber,
  maskCpf,
  maskExpiry,
  maskSecurityCode,
} from './payer';

describe('who pays', () => {
  it.each([
    ['5', '5'],
    ['5299', '529.9'],
    ['5299822', '529.982.2'],
    ['529982247', '529.982.247'],
    ['5299822472', '529.982.247-2'],
    ['529.982.247-25999', '529.982.247-25'],
    ['abc', ''],
  ])('the CPF %s becomes %s', (typed, shown) => {
    expect(maskCpf(typed)).toBe(shown);
  });

  // Os mesmos casos do servidor (HireRulesTests).
  it.each([
    ['529.982.247-25', true],
    ['111.444.777-35', true],
    ['100.000.001-08', true],
    ['529.982.247-26', false],
    ['529.982.247-35', false],
    ['111.111.111-11', false],
    ['529.982.247-2', false],
    ['', false],
  ])('the CPF %s adds up: %s', (text, valid) => {
    expect(isCpf(text)).toBe(valid);
  });

  it.each([
    [' marina@exemplo.com ', true],
    ['marina@exemplo', false],
    ['Marina <marina@exemplo.com>', false],
    ['marina souza@exemplo.com', false],
    ['', false],
  ])('%s is an e-mail: %s', (text, valid) => {
    expect(isEmail(text)).toBe(valid);
  });

  it('masks the card as it is printed', () => {
    expect(maskCardNumber('4000000000000002')).toBe('4000 0000 0000 0002');
    expect(maskCardNumber('4000')).toBe('4000');
    expect(maskCardNumber('4'.repeat(25)).replace(/ /g, '')).toHaveLength(19);
    expect(maskExpiry('1')).toBe('1');
    expect(maskExpiry('12')).toBe('12');
    expect(maskExpiry('12319')).toBe('12/31');
    expect(maskSecurityCode('12a345')).toBe('1234');
  });

  it.each([
    ['4000 0000 0000 0002', true],
    ['4000 0000 0000 0', true],
    ['4000 0000 0000', false],
    ['', false],
  ])('the card %s is long enough: %s', (text, valid) => {
    expect(isCardNumber(text)).toBe(valid);
  });

  it.each([
    ['12/26', true],
    ['01/27', true],
    ['11/26', false],
    ['00/30', false],
    ['13/30', false],
    ['1', false],
  ])('in December 2026, the card until %s still works: %s', (text, valid) => {
    expect(isExpiry(text, '2026-12-28')).toBe(valid);
  });
});
