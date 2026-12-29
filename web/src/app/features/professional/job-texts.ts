import { HireParty } from '../orders/hire.models';

export const cancelledByText = (party: HireParty | null): string =>
  party === 'professional' ? 'Cancelado por você' : 'Cancelado pelo cliente';
