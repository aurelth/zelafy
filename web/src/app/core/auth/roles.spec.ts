import { ROLE_LABELS, isAdmin, isProfessional, roleLabels } from './roles';

describe('roles', () => {
  it('names the roles for the screen', () => {
    expect(ROLE_LABELS).toEqual({
      client: 'Cliente',
      professional: 'Profissional',
      admin: 'Administração',
    });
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

  it('knows who administers: only the admin role counts', () => {
    expect(isAdmin(['client'])).toBe(false);
    expect(isAdmin(['client', 'professional'])).toBe(false);
    expect(isAdmin(['client', 'admin'])).toBe(true);
    expect(isAdmin([])).toBe(false);
    expect(isAdmin(undefined)).toBe(false);
  });

  it('shows an admin as a client and an admin, in the order of the API', () => {
    expect(roleLabels(['client', 'admin'])).toEqual(['Cliente', 'Administração']);
  });
});
