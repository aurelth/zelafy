import { ABOUT_MAX_LENGTH, DOCUMENT_SLOTS } from './atender-catalog';

// O contrato com a API (Zelafy.Marketplace.Domain): os códigos são escritos aqui por extenso de propósito. Se a API
// mudar, este teste cai junto com o contrato. Os serviços e as cidades vêm do catálogo, não daqui.
describe('the Atender catalog', () => {
  it('limits the description to 300 characters, as the API does', () => {
    expect(ABOUT_MAX_LENGTH).toBe(300);
  });

  it('asks for the four documents of the API, in the order of the design, each with title and hint', () => {
    expect(DOCUMENT_SLOTS.map((slot) => slot.type)).toEqual([
      'id-front',
      'id-back',
      'selfie',
      'proof-of-address',
    ]);
    expect(DOCUMENT_SLOTS.map((slot) => slot.title)).toEqual([
      'Frente do documento com foto',
      'Verso do documento',
      'Selfie segurando o documento',
      'Comprovante de residência',
    ]);
    expect(DOCUMENT_SLOTS.every((slot) => slot.hint.endsWith('.'))).toBe(true);
  });
});
