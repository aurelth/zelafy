import { dayText } from './order-texts';
import { Offer, ProposalTerms } from './offer.models';

export const MATERIALS = [
  { value: 'no', label: 'Só mão de obra' },
  { value: 'yes', label: 'Com material' },
] as const;

/** Embaixo do valor: "com material" ou "só mão de obra". */
export const materialText = ({ includesMaterial }: Pick<ProposalTerms, 'includesMaterial'>) =>
  includesMaterial ? 'com material' : 'só mão de obra';

/** "Ter, 5 de janeiro · manhã". */
export const offeredDay = ({ date, period }: Pick<ProposalTerms, 'date' | 'period'>): string =>
  dayText(date, period);

/** "1 proposta", "3 propostas". */
export const proposalsText = (count: number): string =>
  count === 1 ? '1 proposta' : `${count} propostas`;

export type OfferOrder = 'price' | 'day';

/** A ordem dos períodos num dia: quem pode a qualquer hora pode também de manhã. */
const PERIOD_ORDER = ['morning', 'any', 'afternoon'];

const byPrice = (a: Offer, b: Offer): number => a.priceCents - b.priceCents;
const byDay = (a: Offer, b: Offer): number =>
  a.date.localeCompare(b.date) || PERIOD_ORDER.indexOf(a.period) - PERIOD_ORDER.indexOf(b.period);

/** As propostas na ordem pedida; o empate num critério se resolve pelo outro, e o último pela que chegou antes. */
export function sortOffers(offers: readonly Offer[], order: OfferOrder): readonly Offer[] {
  const [first, second] = order === 'price' ? [byPrice, byDay] : [byDay, byPrice];
  return [...offers].sort((a, b) => first(a, b) || second(a, b));
}
