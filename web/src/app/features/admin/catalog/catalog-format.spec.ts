import { CATEGORY_ICONS, QuestionDraft } from './admin-catalog.models';
import { counted, questionSummary } from './catalog-format';

describe('the texts of "Serviços e cidades"', () => {
  it.each([
    [0, 'sem serviços'],
    [1, '1 serviço'],
    [2, '2 serviços'],
  ])('counts %i', (total, text) => {
    expect(counted(total, 'serviço', 'serviços')).toBe(text);
  });

  it.each<[QuestionDraft, string]>([
    [
      { text: 'x', kind: 'one', required: true, options: ['Sim', 'Não'] },
      'Uma escolha, obrigatória: Sim, Não',
    ],
    [
      { text: 'x', kind: 'many', required: false, options: ['Pia', 'Ralo'] },
      'Várias escolhas, opcional: Pia, Ralo',
    ],
    [{ text: 'x', kind: 'number', required: true, options: [] }, 'Número, obrigatória'],
    [{ text: 'x', kind: 'text', required: false, options: [] }, 'Texto curto, opcional'],
  ])('sums up a question', (question, text) => {
    expect(questionSummary(question)).toBe(text);
  });

  // O contrato com a API (Zelafy.Marketplace.Domain.Catalog.CatalogIcons).
  it('offers the twelve icons the API accepts, each with a name of its own', () => {
    expect(CATEGORY_ICONS.map(({ icon }) => icon)).toEqual([
      'air-conditioner',
      'toolbox',
      'cleaning',
      'bolt',
      'faucet',
      'paint-roller',
      'leaf',
      'lock',
      'truck',
      'bricks',
      'window',
      'residence',
    ]);
    expect(new Set(CATEGORY_ICONS.map(({ label }) => label)).size).toBe(12);
  });
});
