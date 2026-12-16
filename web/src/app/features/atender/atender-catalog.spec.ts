import { SERVICES } from '../home/home-content';
import {
  ABOUT_MAX_LENGTH,
  DOCUMENT_MAX_BYTES,
  DOCUMENT_SLOTS,
  DOCUMENT_TYPES_ACCEPTED,
  OFFERED_SERVICES,
  SERVED_CITIES,
} from './atender-catalog';

// O contrato com a API (Zelafy.Marketplace.Domain: OfferedServices, ServedCities, ProfessionalAbout): os
// códigos são escritos aqui por extenso de propósito. Se a API mudar, este teste cai junto com o contrato.
describe('the Atender catalog', () => {
  it('offers the six services the API knows, with the names of the Home, in its order', () => {
    expect(OFFERED_SERVICES.map((service) => service.value)).toEqual([
      'air-conditioning',
      'general-repairs',
      'cleaning',
      'electrical',
      'plumbing',
      'painting',
    ]);
    expect(OFFERED_SERVICES.map((service) => service.label)).toEqual(
      SERVICES.map((service) => service.name),
    );
    expect(OFFERED_SERVICES.map((service) => service.icon)).toEqual(
      SERVICES.map((service) => service.icon),
    );
  });

  it('offers the six cities of Santa Catarina where Zelafy starts, with the codes of the API', () => {
    expect(SERVED_CITIES).toEqual([
      { value: 'blumenau', label: 'Blumenau' },
      { value: 'florianopolis', label: 'Florianópolis' },
      { value: 'balneario-camboriu', label: 'Balneário Camboriú' },
      { value: 'itapema', label: 'Itapema' },
      { value: 'joinville', label: 'Joinville' },
      { value: 'itajai', label: 'Itajaí' },
    ]);
  });

  it('limits the description to 300 characters, as the API does', () => {
    expect(ABOUT_MAX_LENGTH).toBe(300);
  });

  it('has no repeated code', () => {
    const codes = [...OFFERED_SERVICES, ...SERVED_CITIES].map((option) => option.value);

    expect(new Set(codes).size).toBe(codes.length);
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

  it('takes JPG and PNG up to 10 MB, like the API', () => {
    expect(DOCUMENT_TYPES_ACCEPTED).toEqual(['image/jpeg', 'image/png']);
    expect(DOCUMENT_MAX_BYTES).toBe(10 * 1024 * 1024);
  });
});
