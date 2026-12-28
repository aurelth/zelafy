import { formatDate, timeAgo } from './time-ago';

const NOW = new Date('2026-12-17T15:00:00Z');
const ago = (ms: number): string => new Date(NOW.getTime() - ms).toISOString();
const MIN = 60_000;
const HOUR = 60 * MIN;
const DAY = 24 * HOUR;

describe('time-ago', () => {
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
});
