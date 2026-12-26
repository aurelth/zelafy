import { TestBed } from '@angular/core/testing';
import { RoleCode } from '../../core/auth/auth.models';
import { RoleChips } from './role-chips';

describe('RoleChips', () => {
  const render = async (roles: readonly RoleCode[]): Promise<HTMLElement[]> => {
    const fixture = TestBed.createComponent(RoleChips);
    fixture.componentRef.setInput('roles', roles);
    await fixture.whenStable();
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('li zf-chip')];
  };

  it.each<[RoleCode, string, string]>([
    ['client', 'Cliente', 'bg-info'],
    ['professional', 'Profissional', 'bg-accent'],
    ['admin', 'Administração', 'bg-accent'],
  ])('shows the role %s as "%s", in its own color', async (role, label, color) => {
    const [chip] = await render([role]);

    expect(chip.textContent).toBe(label);
    expect(chip.classList.contains(color)).toBe(true);
  });

  it('keeps the order of the API', async () => {
    const chips = await render(['professional', 'client']);

    expect(chips.map((chip) => chip.textContent)).toEqual(['Profissional', 'Cliente']);
  });

  it('shows nothing when there are no roles', async () => {
    expect(await render([])).toEqual([]);
  });
});
