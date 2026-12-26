import { ROLE_LABELS, isAdmin, isProfessional } from './roles';

describe('roles', () => {
  it('names the roles for the screen', () => {
    expect(ROLE_LABELS).toEqual({
      client: 'Cliente',
      professional: 'Profissional',
      admin: 'Administração',
    });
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
});
