import { DocumentType } from './professional-profile.models';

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
