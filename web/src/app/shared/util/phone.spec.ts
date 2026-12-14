import { formatPhone, isMobilePhone, maskPhone, phoneDigits } from './phone';

describe('phone helpers', () => {
  describe('phoneDigits', () => {
    it('keeps only the digits', () => {
      expect(phoneDigits('(47) 98888-7766')).toBe('47988887766');
    });

    it('cuts anything past 11 digits', () => {
      expect(phoneDigits('479888877661234')).toBe('47988887766');
    });

    it('drops the country code of a pasted number with 13 digits', () => {
      expect(phoneDigits('+55 47 98888-7766')).toBe('47988887766');
    });

    it('does not mistake the 55 area code for the country code', () => {
      // DDD 55 com 11 dígitos, e com um dígito a mais enquanto a pessoa digita.
      expect(phoneDigits('55988887766')).toBe('55988887766');
      expect(phoneDigits('559888877661')).toBe('55988887766');
    });

    it('treats a number with the country code AND the 55 area code as 13 digits', () => {
      expect(phoneDigits('+55 55 98888-7766')).toBe('55988887766');
    });

    it('ignores invisible marks pasted from a contact list', () => {
      expect(phoneDigits('‪(47) 98888-7766‬')).toBe('47988887766');
    });
  });

  describe('formatPhone', () => {
    it.each([
      ['', ''],
      ['4', '(4'],
      ['47', '(47'],
      ['479', '(47) 9'],
      ['4798888', '(47) 98888'],
      ['47988887', '(47) 98888-7'],
      ['47988887766', '(47) 98888-7766'],
      ['479888877669999', '(47) 98888-7766'],
      ['(47) 98888-7766', '(47) 98888-7766'],
      ['abc', ''],
    ])('formats %j as %j', (input, expected) => {
      expect(formatPhone(input)).toBe(expected);
    });

    it('is stable: formatting a formatted number changes nothing', () => {
      const once = formatPhone('47988887766');

      expect(formatPhone(once)).toBe(once);
    });
  });

  describe('isMobilePhone', () => {
    it('accepts a full mobile number, formatted or not', () => {
      expect(isMobilePhone('(47) 98888-7766')).toBe(true);
      expect(isMobilePhone('47988887766')).toBe(true);
      expect(isMobilePhone('+55 47 98888-7766')).toBe(true);
    });

    it('refuses a number with a digit missing', () => {
      expect(isMobilePhone('(47) 98888-776')).toBe(false);
    });

    it('refuses a landline (the ninth digit is not a 9 after the area code)', () => {
      expect(isMobilePhone('(47) 38888-7766')).toBe(false);
    });

    it('refuses empty text', () => {
      expect(isMobilePhone('')).toBe(false);
    });
  });

  describe('maskPhone', () => {
    it('hides the middle, like the API does', () => {
      expect(maskPhone('(47) 98888-7766')).toBe('(47) 9****-7766');
    });
  });
});
