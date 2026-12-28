import { ORDER } from '../../../testing/order-fakes';
import { momentText, placeText, scheduleText, serviceText } from './order-texts';

describe('the texts of an order', () => {
  it('say the service and the place that professionals see', () => {
    expect(serviceText(ORDER.service)).toBe('Elétrica · Chuveiro');
    expect(placeText(ORDER.address)).toBe('Centro, Blumenau, SC');
  });

  it('say when', () => {
    expect(scheduleText(ORDER.schedule)).toBe('Ter, 5 de janeiro · qualquer horário');
    expect(scheduleText({ timing: 'date', date: '2027-01-05', period: null })).toBe(
      'Ter, 5 de janeiro',
    );
    expect(scheduleText({ timing: 'soon', date: null, period: null })).toBe('O quanto antes');
    expect(scheduleText({ timing: 'flexible', date: null, period: null })).toBe('Sou flexível');
  });

  it('say the moment in the time of Brasília', () => {
    expect(momentText('2026-12-28T19:20:00Z')).toBe('28 de dezembro, às 16h20');
    expect(momentText('2027-01-01T01:05:00Z')).toBe('31 de dezembro, às 22h05');
  });
});
