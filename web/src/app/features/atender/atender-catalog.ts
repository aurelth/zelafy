import { CardOption } from '../../shared/ui/option-cards/option-cards';
import { CheckOption } from '../../shared/ui/check-list/check-list';
import { SERVICES } from '../home/home-content';

/**
 * O que o profissional pode escolher no passo 1. Os códigos são os da API (o contrato é conferido no spec da
 * tela): a API só aceita estes e recusa qualquer outro.
 */
export const OFFERED_SERVICES: readonly CardOption[] = SERVICES.map((service) => ({
  value: service.code,
  label: service.name,
  icon: service.icon,
}));

/** As seis cidades de Santa Catarina em que o Zelafy começa (decisão do Aurel em 2026-12-15). */
export const SERVED_CITIES: readonly CheckOption[] = [
  { value: 'blumenau', label: 'Blumenau' },
  { value: 'florianopolis', label: 'Florianópolis' },
  { value: 'balneario-camboriu', label: 'Balneário Camboriú' },
  { value: 'itapema', label: 'Itapema' },
  { value: 'joinville', label: 'Joinville' },
  { value: 'itajai', label: 'Itajaí' },
];

/** O limite da descrição (a API conta do mesmo jeito que o navegador: `length`). */
export const ABOUT_MAX_LENGTH = 300;
