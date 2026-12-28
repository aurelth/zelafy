import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { Calendar } from './calendar';

@Component({
  imports: [Calendar],
  template: `<zf-calendar
    min="2026-12-28"
    max="2027-03-28"
    today="2026-12-28"
    [value]="value()"
    (picked)="value.set($event)"
  />`,
})
class Host {
  readonly value = signal<string | null>(null);
}

describe('Calendar', () => {
  const render = async (value: string | null = null) => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.value.set(value);
    const root = fixture.nativeElement as HTMLElement;
    document.body.appendChild(root);
    await fixture.whenStable();
    const day = (date: string) => root.querySelector<HTMLButtonElement>(`[data-day="${date}"]`)!;
    return {
      root,
      host: fixture.componentInstance,
      day,
      title: () => textOf(root.querySelector('[aria-live]')!),
      arrow: (label: string) =>
        root.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!,
      settle: () => fixture.whenStable(),
      press: async (key: string): Promise<KeyboardEvent> => {
        const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
        document.activeElement!.dispatchEvent(event);
        await fixture.whenStable();
        return event;
      },
    };
  };

  afterEach(() => {
    document.body.innerHTML = '';
  });

  it('opens on the first day that can be chosen, with the days before it turned off', async () => {
    const { title, day, root } = await render();

    expect(title()).toBe('Dezembro de 2026');
    expect(day('2026-12-27').disabled).toBe(true);
    expect(day('2026-12-28').disabled).toBe(false);
    expect(day('2026-12-28').getAttribute('aria-current')).toBe('date');
    expect(day('2026-12-28').getAttribute('aria-label')).toBe('Seg, 28 de dezembro');
    expect(root.querySelectorAll('[data-day][tabindex="0"]')).toHaveLength(1);
  });

  it('gives the chosen day and marks it', async () => {
    const { host, day, settle } = await render();

    day('2026-12-30').click();
    await settle();

    expect(host.value()).toBe('2026-12-30');
    expect(day('2026-12-30').parentElement!.getAttribute('aria-selected')).toBe('true');
  });

  it('goes from month to month, and stops at the first and at the last', async () => {
    const { title, arrow, day, settle } = await render();
    expect(arrow('Mês anterior').disabled).toBe(true);

    for (const month of ['Janeiro', 'Fevereiro', 'Março']) {
      arrow('Próximo mês').click();
      await settle();
      expect(title()).toBe(`${month} de 2027`);
    }
    expect(arrow('Próximo mês').disabled).toBe(true);
    expect(day('2027-03-28').disabled).toBe(false);
    expect(day('2027-03-29').disabled).toBe(true);

    arrow('Mês anterior').click();
    await settle();
    expect(title()).toBe('Fevereiro de 2027');
  });

  it('walks with the keyboard, through the months, without leaving the days that can be chosen', async () => {
    const { day, press } = await render('2026-12-30');
    day('2026-12-30').focus();
    const at = () => (document.activeElement as HTMLElement).dataset['day'];

    expect((await press('ArrowRight')).defaultPrevented).toBe(true);
    expect(at()).toBe('2026-12-31');
    await press('ArrowDown');
    expect(at()).toBe('2027-01-07');
    await press('ArrowUp');
    await press('ArrowLeft');
    expect(at()).toBe('2026-12-30');
    await press('PageUp');
    expect(at()).toBe('2026-12-28');
    await press('PageDown');
    expect(at()).toBe('2027-01-28');
    expect((await press('a')).defaultPrevented).toBe(false);
    expect(at()).toBe('2027-01-28');
  });
});
