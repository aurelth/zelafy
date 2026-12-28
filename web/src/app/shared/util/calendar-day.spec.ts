import {
  addDays,
  addMonths,
  dayAndMonth,
  dayOf,
  firstOfMonth,
  sayDay,
  sayDayInFull,
  sayMonth,
  weeksOfMonth,
} from './calendar-day';

describe('the days of the calendar', () => {
  it('are the ones of Brasília, not of the computer', () => {
    expect(dayOf(new Date('2026-12-29T02:59:00Z'))).toBe('2026-12-28');
    expect(dayOf(new Date('2026-12-29T03:00:00Z'))).toBe('2026-12-29');
  });

  it('go over the end of the month and of the year', () => {
    expect(addDays('2026-12-28', 90)).toBe('2027-03-28');
    expect(addDays('2027-01-01', -1)).toBe('2026-12-31');
    expect(firstOfMonth('2026-12-28', 1)).toBe('2027-01-01');
  });

  it('go to the same day of the next month, or to its last day', () => {
    expect(addMonths('2026-12-28', 1)).toBe('2027-01-28');
    expect(addMonths('2027-01-31', 1)).toBe('2027-02-28');
    expect(addMonths('2027-03-31', -1)).toBe('2027-02-28');
  });

  it('are in weeks from Sunday to Saturday, empty outside the month', () => {
    const weeks = weeksOfMonth('2027-01-15');

    expect(weeks).toHaveLength(6);
    expect(weeks[0]).toEqual([null, null, null, null, null, '2027-01-01', '2027-01-02']);
    expect(weeks[5]).toEqual(['2027-01-31', null, null, null, null, null, null]);
    expect(weeksOfMonth('2026-02-10')).toHaveLength(4);
  });

  it('are written as people say them', () => {
    expect(sayDay('2027-01-05')).toBe('Ter, 5 de janeiro');
    expect(sayDay('2027-01-02')).toBe('Sáb, 2 de janeiro');
    expect(sayDayInFull('2026-12-28')).toBe('segunda, 28 de dezembro');
    expect(sayMonth('2027-03-10')).toBe('Março de 2027');
    expect(dayAndMonth('2027-01-01')).toBe('1º de janeiro');
  });
});
