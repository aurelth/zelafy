import {
  ADMIN_CATALOG,
  CURITIBA,
  servicesOf,
  withCategory,
} from '../../../../testing/catalog-fakes';
import {
  LATE_AFTER_MS,
  cityNames,
  documentMeta,
  dotMask,
  endSentence,
  formatDateTime,
  isLate,
  serviceNames,
} from './verification-format';

const NOW = new Date('2026-12-17T15:00:00Z');
const ago = (ms: number): string => new Date(NOW.getTime() - ms).toISOString();
const MIN = 60_000;
const HOUR = 60 * MIN;
const DAY = 24 * HOUR;

describe('verification-format', () => {
  describe('formatDateTime', () => {
    it('writes the date and the time of Brasília, the way the approved boards do', () => {
      // 17:08 UTC é 14:08 em Brasília (UTC-3, sem horário de verão).
      expect(formatDateTime('2026-12-15T17:08:00Z')).toBe('15/12/2026 às 14:08');
    });

    it('uses the day of Brasília, not the one of UTC, around midnight', () => {
      expect(formatDateTime('2026-12-16T02:30:00Z')).toBe('15/12/2026 às 23:30');
      expect(formatDateTime('2026-12-16T03:00:00Z')).toBe('16/12/2026 às 00:00');
    });

    it('keeps two digits for the hour and the minute', () => {
      expect(formatDateTime('2026-01-05T12:05:00Z')).toBe('05/01/2026 às 09:05');
    });
  });

  describe('isLate', () => {
    it('is late only after more than 24 hours of waiting', () => {
      expect(isLate(ago(LATE_AFTER_MS - 1), NOW)).toBe(false);
      expect(isLate(ago(LATE_AFTER_MS), NOW)).toBe(false);
      expect(isLate(ago(LATE_AFTER_MS + 1), NOW)).toBe(true);
      expect(isLate(ago(2 * DAY), NOW)).toBe(true);
    });

    it('is not late without a date of submission', () => {
      expect(isLate(null, NOW)).toBe(false);
    });
  });

  describe('endSentence', () => {
    it('adds the period that is missing', () => {
      expect(endSentence('Por Madonna')).toBe('Por Madonna.');
    });

    it.each(['Por Carlos D.', 'Pronto!', 'Pronto?'])('keeps a single end mark: %s', (text) => {
      expect(endSentence(text)).toBe(text);
    });
  });

  describe('dotMask', () => {
    it('swaps every asterisk for a dot, keeping the digits of the API', () => {
      expect(dotMask('(47) 9****-1234')).toBe('(47) 9••••-1234');
    });

    it('leaves a text with no asterisk as it is', () => {
      expect(dotMask('(47) 91234-5678')).toBe('(47) 91234-5678');
    });
  });

  describe('names of services and cities', () => {
    const SOME = ['plumbing-leaks', 'electrical-shower', 'electrical-panel'];

    it('writes only the categories in the queue, in the order of the catalog', () => {
      expect(serviceNames(ADMIN_CATALOG, SOME)).toBe('Elétrica · Hidráulica');
    });

    it('writes the services too in the open case, unless the person does all of the category', () => {
      expect(serviceNames(ADMIN_CATALOG, [...SOME, ...servicesOf('painting')], true)).toBe(
        'Elétrica: Chuveiro e Quadro de energia · Hidráulica: Vazamentos · Pintura',
      );
    });

    it('writes the names of the cities, with the state only when one is outside Santa Catarina', () => {
      const curitiba = {
        ...CURITIBA,
        active: false,
        professionals: 1,
        waiting: 0,
        openingText: '',
      };
      const wider = { ...ADMIN_CATALOG, cities: [...ADMIN_CATALOG.cities, curitiba] };

      expect(cityNames(wider, ['itajai', 'blumenau'])).toBe('Blumenau · Itajaí');
      expect(cityNames(wider, ['curitiba', 'blumenau'])).toBe('Blumenau, SC · Curitiba, PR');
    });

    it('still names what is turned off: the person keeps the choice', () => {
      const off = withCategory('painting', (category) => ({ ...category, active: false }));

      expect(serviceNames(off, servicesOf('painting'))).toBe('Pintura');
    });

    it('shows a code the catalog does not know as it came, at the end, instead of hiding it', () => {
      expect(serviceNames(ADMIN_CATALOG, ['new-service', 'electrical-shower'])).toBe(
        'Elétrica · new-service',
      );
      expect(cityNames(ADMIN_CATALOG, ['nowhere'])).toBe('nowhere');
    });

    it('shows the codes when the catalog did not come', () => {
      expect(serviceNames(null, ['electrical-shower'], true)).toBe('electrical-shower');
      expect(cityNames(null, ['blumenau'])).toBe('blumenau');
    });

    it('gives an empty text for an empty list', () => {
      expect(serviceNames(ADMIN_CATALOG, [])).toBe('');
      expect(cityNames(ADMIN_CATALOG, [])).toBe('');
    });
  });

  it('writes the file of a document with its size', () => {
    expect(
      documentMeta({
        type: 'selfie',
        fileName: 'IMG_2041.jpg',
        sizeBytes: 2.4 * 1024 * 1024,
        contentType: 'image/jpeg',
        uploadedAt: '2026-12-15T14:00:00Z',
      }),
    ).toBe('IMG_2041.jpg · 2,4 MB');
  });
});
