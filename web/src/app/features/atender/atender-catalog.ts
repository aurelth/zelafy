import { CardOption } from '../../shared/ui/option-cards/option-cards';
import { CheckOption } from '../../shared/ui/check-list/check-list';
import { SERVICES } from '../home/home-content';
import { DocumentType } from './professional-profile.models';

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

/** Um dos quatro documentos do passo 2, com o que a tela diz sobre ele (desenho aprovado em 2026-12-15). */
export interface DocumentSlot {
  /** O código da API, o mesmo da rota `documents/{type}`. */
  readonly type: DocumentType;
  readonly title: string;
  readonly hint: string;
}

/** Os quatro documentos, na ordem da tela. Todos são obrigatórios: a API só aceita enviar com os quatro. */
export const DOCUMENT_SLOTS: readonly DocumentSlot[] = [
  {
    type: 'id-front',
    title: 'Frente do documento com foto',
    hint: 'RG ou CNH aberta, com o documento inteiro na foto.',
  },
  {
    type: 'id-back',
    title: 'Verso do documento',
    hint: 'A parte de trás, com o mesmo cuidado.',
  },
  {
    type: 'selfie',
    title: 'Selfie segurando o documento',
    hint: 'Seu rosto e o documento precisam aparecer juntos, em local iluminado.',
  },
  {
    type: 'proof-of-address',
    title: 'Comprovante de residência',
    hint: 'Conta de luz, água, telefone ou internet recente, no seu nome.',
  },
];

/** O que a API aceita de foto: JPG ou PNG, até 10 MB (a API confere o conteúdo; a tela só avisa antes). */
export const DOCUMENT_TYPES_ACCEPTED = ['image/jpeg', 'image/png'] as const;
export const DOCUMENT_MAX_BYTES = 10 * 1024 * 1024;
