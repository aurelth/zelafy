import { OFFER } from '../../../testing/order-fakes';
import { sortOffers } from './offer-texts';
import { Offer } from './offer.models';

describe('sortOffers', () => {
  const offer = (id: string, change: Partial<Offer>): Offer => ({ ...OFFER, id, ...change });
  const ids = (offers: readonly Offer[]): string => offers.map(({ id }) => id).join('');

  it('by price: the cheapest first; the same price, the soonest', () => {
    const offers = [
      offer('a', { priceCents: 200, date: '2027-01-03' }),
      offer('b', { priceCents: 100, date: '2027-01-05' }),
      offer('c', { priceCents: 100, date: '2027-01-04' }),
    ];

    expect(ids(sortOffers(offers, 'price'))).toBe('cba');
    expect(ids(offers)).toBe('abc');
  });

  it('by day: the soonest first, the morning before the afternoon; the same moment, the cheapest', () => {
    const offers = [
      offer('a', { period: 'afternoon' }),
      offer('b', { period: 'any' }),
      offer('c', { period: 'morning', priceCents: 300 }),
      offer('d', { period: 'morning', priceCents: 200 }),
      offer('e', { date: '2027-01-04', period: 'afternoon' }),
    ];

    expect(ids(sortOffers(offers, 'day'))).toBe('edcba');
  });
});
