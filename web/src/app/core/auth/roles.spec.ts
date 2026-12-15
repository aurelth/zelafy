import { ROLE_LABELS, isProfessional, roleLabels } from './roles';

describe('roles', () => {
  it('names the two roles for the screen', () => {
    expect(ROLE_LABELS).toEqual({ client: 'Cliente', professional: 'Profissional' });
  });

  it('turns the roles of the API into the texts of the screen, in the same order', () => {
    expect(roleLabels(['professional', 'client'])).toEqual(['Profissional', 'Cliente']);
  });

  it('has no labels when there are no roles yet', () => {
    expect(roleLabels([])).toEqual([]);
    expect(roleLabels(undefined)).toEqual([]);
  });

  it('knows who attends: only the professional role counts', () => {
    expect(isProfessional(['client'])).toBe(false);
    expect(isProfessional(['professional'])).toBe(true);
    expect(isProfessional(['client', 'professional'])).toBe(true);
    expect(isProfessional([])).toBe(false);
    expect(isProfessional(undefined)).toBe(false);
  });
});
