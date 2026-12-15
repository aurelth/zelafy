import { firstName, initials } from './person';

describe('firstName', () => {
  it.each([
    ['Marina Souza', 'Marina'],
    ['  Marina   Souza  ', 'Marina'],
    ['Marina', 'Marina'],
    ['Ana Beatriz de Oliveira', 'Ana'],
  ])('takes the first name of "%s"', (name, expected) => {
    expect(firstName(name)).toBe(expected);
  });

  it.each([[null], [undefined], [''], ['   ']])('has no first name for %p', (name) => {
    expect(firstName(name)).toBeNull();
  });
});

describe('initials', () => {
  it.each([
    ['Marina Souza', 'MS'],
    ['Ana Beatriz de Oliveira', 'AO'],
    ['  rafael   pereira ', 'RP'],
    ['Érica Álvares', 'ÉÁ'],
    ['Marina', 'M'],
  ])('makes "%s" into "%s"', (name, expected) => {
    expect(initials(name)).toBe(expected);
  });

  it.each([[null], [undefined], [''], ['   ']])('is empty for %p', (name) => {
    expect(initials(name)).toBe('');
  });
});
