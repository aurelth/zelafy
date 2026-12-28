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
  formatDate,
  formatDateTime,
  isLate,
  serviceNames,
  timeAgo,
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

  describe('formatDate', () => {
    it('writes day, month and year with two digits each', () => {
      expect(formatDate('2026-11-03T12:00:00Z')).toBe('03/11/2026');
    });
  });

  describe('timeAgo', () => {
    it.each([
      [0, 'agora mesmo'],
      [59_000, 'agora mesmo'],
      [MIN, 'há 1 min'],
      [12 * MIN + 30_000, 'há 12 min'],
      [59 * MIN + 59_000, 'há 59 min'],
      [HOUR, 'há 1 h'],
      [2 * HOUR + 10 * MIN, 'há 2 h'],
      [23 * HOUR + 59 * MIN, 'há 23 h'],
      [DAY, 'ontem'],
      [26 * HOUR, 'ontem'],
      [47 * HOUR + 59 * MIN, 'há 2 dias'],
      [2 * DAY, 'há 2 dias'],
      [3 * DAY + 5 * HOUR, 'há 3 dias'],
      [29 * DAY, 'há 29 dias'],
    ])('says what happened %i ms ago: %s', (elapsed, text) => {
      expect(timeAgo(ago(elapsed), NOW)).toBe(text);
    });

    it('counts the days of the calendar of Brasília once 24 hours have passed', () => {
      // 17/12 às 03:00 em Brasília; 25 h antes é 16/12 às 02:00: ontem.
      const early = new Date('2026-12-17T06:00:00Z');
      expect(timeAgo('2026-12-16T05:00:00Z', early)).toBe('ontem');
      // 36 h antes de 17/12 às 12:00 é 15/12 às 23:59: faz dois dias, e não "ontem".
      expect(timeAgo('2026-12-16T02:59:00Z', NOW)).toBe('há 2 dias');
    });

    it('still counts hours, not days, up to 24 hours, even across midnight', () => {
      // 23 h entre 16/12 às 02:00 e 17/12 às 01:00 em Brasília.
      expect(timeAgo('2026-12-16T05:00:00Z', new Date('2026-12-17T04:00:00Z'))).toBe('há 23 h');
    });

    it('gives the date from 30 days on, in the day of Brasília', () => {
      expect(timeAgo(ago(30 * DAY), NOW)).toBe('em 17/11/2026');
    });

    it('treats a time in the future (a computer clock set back) as "agora mesmo"', () => {
      expect(timeAgo(ago(-5 * MIN), NOW)).toBe('agora mesmo');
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
