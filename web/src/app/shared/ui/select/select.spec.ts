import { jest } from '@jest/globals';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { SEARCH_FROM, Select, SelectOption } from './select';

const THREE: readonly SelectOption[] = [
  {
    value: 'ar',
    label: 'Ar-condicionado',
    hint: 'Instalação, limpeza e manutenção',
    icon: 'air-conditioner',
  },
  {
    value: 'reparos',
    label: 'Reparos gerais',
    hint: 'Montagem e pequenos reparos',
    icon: 'toolbox',
  },
  {
    value: 'limpeza',
    label: 'Limpeza',
    hint: 'Residencial, pós-obra e estofados',
    icon: 'cleaning',
  },
];

const SIX: readonly SelectOption[] = [
  ...THREE,
  { value: 'eletrica', label: 'Elétrica', hint: 'Tomadas, chuveiros e quadro', icon: 'bolt' },
  { value: 'hidraulica', label: 'Hidráulica', hint: 'Vazamentos e torneiras', icon: 'faucet' },
  { value: 'pintura', label: 'Pintura', hint: 'Paredes, tetos e portas', icon: 'paint-roller' },
];

@Component({
  imports: [Select],
  template: `
    <button id="outside" type="button">fora</button>
    <zf-select
      label="Serviço"
      placeholder="Escolha o serviço"
      searchLabel="Buscar serviço"
      emptyText="Nenhum serviço encontrado."
      [options]="options()"
      [invalid]="problem() !== null"
      [describedBy]="problem()"
      [(value)]="value"
    />
  `,
})
class Host {
  readonly options = signal<readonly SelectOption[]>(THREE);
  readonly value = signal<string | null>(null);
  readonly problem = signal<string | null>(null);
}

describe('Select', () => {
  const render = async (
    options: readonly SelectOption[] = THREE,
    initial: string | null = null,
  ) => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.options.set(options);
    fixture.componentInstance.value.set(initial);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;

    const trigger = (): HTMLButtonElement => root.querySelector<HTMLButtonElement>('.trigger')!;
    const panel = (): HTMLElement | null => root.querySelector('.panel');
    const rows = (): HTMLButtonElement[] => [
      ...root.querySelectorAll<HTMLButtonElement>('[role="option"]'),
    ];
    const search = (): HTMLInputElement | null => root.querySelector('.search-input');
    const settle = (): Promise<void> => fixture.whenStable();
    const press = async (key: string, target: HTMLElement = trigger()): Promise<KeyboardEvent> => {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
      target.dispatchEvent(event);
      await settle();
      return event;
    };
    const type = async (text: string): Promise<void> => {
      search()!.value = text;
      search()!.dispatchEvent(new Event('input', { bubbles: true }));
      await settle();
    };
    const open = async (): Promise<void> => {
      trigger().click();
      await settle();
    };
    return {
      fixture,
      host: fixture.componentInstance,
      root,
      trigger,
      panel,
      rows,
      search,
      settle,
      press,
      type,
      open,
    };
  };

  afterEach(() => {
    document.body.innerHTML = '';
  });

  describe('closed', () => {
    it('names the field by its visible label', async () => {
      const { root, trigger } = await render();
      const label = root.querySelector('label')!;

      expect(label.textContent).toBe('Serviço');
      expect(label.getAttribute('for')).toBe(trigger().id);
    });

    it('is a combobox that starts closed and shows the hint text until something is chosen', async () => {
      const { trigger, panel } = await render();

      expect(trigger().getAttribute('role')).toBe('combobox');
      expect(trigger().getAttribute('aria-haspopup')).toBe('listbox');
      expect(trigger().getAttribute('aria-expanded')).toBe('false');
      expect(trigger().hasAttribute('aria-controls')).toBe(false);
      expect(textOf(trigger())).toBe('Escolha o serviço');
      expect(panel()).toBeNull();
    });

    it('shows the icon and the name of the chosen option', async () => {
      const { trigger } = await render(THREE, 'reparos');

      expect(textOf(trigger())).toBe('Reparos gerais');
      expect(trigger().querySelector('.tile zf-icon')).not.toBeNull();
    });

    it('shows the hint text when the value matches no option', async () => {
      const { trigger } = await render(THREE, 'nao-existe');

      expect(textOf(trigger())).toBe('Escolha o serviço');
    });
  });

  describe('opening with the mouse', () => {
    it('opens the list below the field and closes it on a second click', async () => {
      const { trigger, panel, open } = await render();

      await open();
      expect(panel()).not.toBeNull();
      expect(trigger().getAttribute('aria-expanded')).toBe('true');
      expect(trigger().classList).toContain('open');

      await open();
      expect(panel()).toBeNull();
      expect(trigger().getAttribute('aria-expanded')).toBe('false');
    });

    it('lists every option as a role="option" with name and hint, inside a labelled listbox', async () => {
      const { root, trigger, rows, open } = await render();

      await open();
      const list = root.querySelector('[role="listbox"]')!;

      expect(list.getAttribute('aria-label')).toBe('Serviço');
      expect(trigger().getAttribute('aria-controls')).toBe(list.id);
      const part = (row: Element, selector: string): string => textOf(row.querySelector(selector)!);
      expect(rows().map((row) => part(row, '.option-name'))).toEqual([
        'Ar-condicionado',
        'Reparos gerais',
        'Limpeza',
      ]);
      expect(rows().map((row) => part(row, '.option-hint'))).toEqual([
        'Instalação, limpeza e manutenção',
        'Montagem e pequenos reparos',
        'Residencial, pós-obra e estofados',
      ]);
      expect(rows().every((row) => row.getAttribute('tabindex') === '-1')).toBe(true);
    });

    it('marks the chosen option with the check, the colors and aria-selected', async () => {
      const { rows, open } = await render(THREE, 'reparos');

      await open();

      expect(rows().map((row) => row.getAttribute('aria-selected'))).toEqual([
        'false',
        'true',
        'false',
      ]);
      expect(rows()[1].classList).toContain('selected');
      expect(rows()[1].querySelector('.check')).not.toBeNull();
      expect(rows()[0].querySelector('.check')).toBeNull();
    });

    it('does not draw the keyboard ring on any option', async () => {
      const { root, open } = await render(THREE, 'reparos');

      await open();

      expect(root.querySelector('.option.active')).toBeNull();
    });

    it('chooses the clicked option, closes the list and gives the focus back to the field', async () => {
      const { host, trigger, panel, rows, open, settle } = await render();

      await open();
      rows()[2].click();
      await settle();

      expect(host.value()).toBe('limpeza');
      expect(panel()).toBeNull();
      expect(textOf(trigger())).toBe('Limpeza');
      expect(document.activeElement).toBe(trigger());
    });

    it('keeps the focus where it is when the mouse goes down on an option, so the field does not blur', async () => {
      const { rows, open } = await render();

      await open();
      const down = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
      rows()[0].dispatchEvent(down);

      expect(down.defaultPrevented).toBe(true);
    });

    it('closes on a click outside, and stays open on a click inside the list', async () => {
      const { panel, root, open, settle } = await render();

      await open();
      root.querySelector<HTMLElement>('.panel')!.click();
      await settle();
      expect(panel()).not.toBeNull();

      document.body.click();
      await settle();
      expect(panel()).toBeNull();
    });

    it('closes when the focus goes to something outside, and not when it moves inside', async () => {
      const { panel, trigger, rows, open, settle } = await render();
      const outside = document.getElementById('outside')!;

      await open();
      trigger().dispatchEvent(
        new FocusEvent('focusout', { bubbles: true, relatedTarget: rows()[0] }),
      );
      await settle();
      expect(panel()).not.toBeNull();

      trigger().dispatchEvent(
        new FocusEvent('focusout', { bubbles: true, relatedTarget: outside }),
      );
      await settle();
      expect(panel()).toBeNull();
    });
  });

  describe('keyboard', () => {
    it.each(['ArrowDown', 'Enter', ' '])('opens with %s', async (key) => {
      const { trigger, panel, press } = await render();

      const event = await press(key);

      expect(panel()).not.toBeNull();
      expect(trigger().getAttribute('aria-expanded')).toBe('true');
      expect(event.defaultPrevented).toBe(true);
    });

    it('opens with ArrowUp on the last option when nothing is chosen', async () => {
      const { trigger, rows, press } = await render();

      await press('ArrowUp');

      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[2].id);
      expect(rows()[2].classList).toContain('active');
    });

    it('starts on the chosen option, and on the first one when nothing is chosen', async () => {
      const first = await render();
      await first.press('ArrowDown');
      expect(first.trigger().getAttribute('aria-activedescendant')).toBe(first.rows()[0].id);

      TestBed.resetTestingModule();
      document.body.innerHTML = '';
      const chosen = await render(THREE, 'reparos');
      await chosen.press('ArrowDown');
      expect(chosen.trigger().getAttribute('aria-activedescendant')).toBe(chosen.rows()[1].id);
    });

    it('moves the active option with the arrows, wrapping at both ends, and draws the ring on it', async () => {
      const { trigger, rows, press } = await render();

      await press('ArrowDown'); // abre na primeira
      await press('ArrowDown');
      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[1].id);
      expect(rows().map((row) => row.classList.contains('active'))).toEqual([false, true, false]);

      await press('ArrowDown');
      await press('ArrowDown');
      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[0].id);

      await press('ArrowUp');
      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[2].id);
    });

    it('goes to the first and the last option with Home and End', async () => {
      const { trigger, rows, press } = await render();

      await press('ArrowDown');
      const end = await press('End');
      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[2].id);
      expect(end.defaultPrevented).toBe(true);

      await press('Home');
      expect(trigger().getAttribute('aria-activedescendant')).toBe(rows()[0].id);
    });

    it.each(['Enter', ' '])('chooses the active option with %s and closes', async (key) => {
      const { host, panel, trigger, press } = await render();

      await press('ArrowDown');
      await press('ArrowDown');
      await press(key);

      expect(host.value()).toBe('reparos');
      expect(panel()).toBeNull();
      expect(document.activeElement).toBe(trigger());
    });

    it('closes with Escape without changing the choice, and gives the focus back', async () => {
      const { host, panel, trigger, press } = await render(THREE, 'ar');

      await press('ArrowDown');
      await press('ArrowDown');
      const escape = await press('Escape');

      expect(escape.defaultPrevented).toBe(true);
      expect(panel()).toBeNull();
      expect(host.value()).toBe('ar');
      expect(document.activeElement).toBe(trigger());
    });

    it('leaves Escape alone when the list is closed, so a dialog around it can use it', async () => {
      const { press } = await render();

      const escape = await press('Escape');

      expect(escape.defaultPrevented).toBe(false);
    });

    it('does not catch the keys it does not use, so Tab and typing keep working', async () => {
      const { panel, press } = await render();

      for (const key of ['Tab', 'a', 'Home', 'End']) {
        const event = await press(key);
        expect(event.defaultPrevented).toBe(false);
      }
      expect(panel()).toBeNull();
    });

    it('stops the click that the Space key would send on key up, so it does not toggle the list again', async () => {
      const { trigger, settle } = await render();

      const keyup = new KeyboardEvent('keyup', { key: ' ', bubbles: true, cancelable: true });
      trigger().dispatchEvent(keyup);
      await settle();

      expect(keyup.defaultPrevented).toBe(true);
    });

    it('keeps the active option in view when the list is taller than the panel', async () => {
      const scrollIntoView = jest.fn<(options?: ScrollIntoViewOptions) => void>();
      HTMLElement.prototype.scrollIntoView = scrollIntoView;
      try {
        const { rows, press } = await render();

        await press('ArrowDown');
        await press('ArrowDown');

        expect(scrollIntoView).toHaveBeenLastCalledWith({ block: 'nearest' });
        expect(scrollIntoView.mock.contexts.at(-1)).toBe(rows()[1]);
      } finally {
        // @ts-expect-error o jsdom não tem este método: volta a como era
        delete HTMLElement.prototype.scrollIntoView;
      }
    });
  });

  describe('rows', () => {
    it('are the tall kind (60 px) with an icon or a hint, and the short kind (48 px) without either', async () => {
      const { host, rows, open, settle } = await render();
      host.options.set([
        { value: 'a', label: 'Só o nome' },
        { value: 'b', label: 'Com apoio', hint: 'Uma linha' },
        { value: 'c', label: 'Com ícone', icon: 'bolt' },
      ]);
      await settle();

      await open();

      expect(rows().map((row) => row.classList.contains('rich'))).toEqual([false, true, true]);
    });
  });

  describe('search', () => {
    it(`only appears with more than ${SEARCH_FROM} options`, async () => {
      const few = await render(THREE);
      await few.open();
      expect(few.search()).toBeNull();

      TestBed.resetTestingModule();
      document.body.innerHTML = '';
      const five = await render(SIX.slice(0, SEARCH_FROM));
      await five.open();
      expect(five.search()).toBeNull();

      TestBed.resetTestingModule();
      document.body.innerHTML = '';
      const six = await render(SIX);
      await six.open();
      expect(six.search()).not.toBeNull();
    });

    it('is a labelled search box that takes the focus when the list opens', async () => {
      const { root, search, open } = await render(SIX);

      await open();
      const box = search()!;

      expect(box.getAttribute('aria-label')).toBe('Buscar serviço');
      expect(box.getAttribute('placeholder')).toBe('Buscar serviço');
      expect(box.getAttribute('role')).toBe('combobox');
      expect(box.getAttribute('aria-controls')).toBe(root.querySelector('[role="listbox"]')!.id);
      expect(document.activeElement).toBe(box);
    });

    it('filters the options as you type, ignoring accents and capital letters', async () => {
      const { rows, open, type } = await render(SIX);

      await open();
      await type('ELETR');

      expect(rows().map((row) => textOf(row.querySelector('.option-name')!))).toEqual(['Elétrica']);
    });

    it('also finds a word from the middle of the name', async () => {
      const { rows, open, type } = await render(SIX);

      await open();
      await type('gerais');

      expect(rows().map((row) => textOf(row.querySelector('.option-name')!))).toEqual([
        'Reparos gerais',
      ]);
    });

    it('says when nothing was found, to the eye and to the screen reader', async () => {
      const { root, rows, open, type } = await render(SIX);

      await open();
      await type('xyz');

      expect(rows()).toHaveLength(0);
      expect(textOf(root.querySelector('.empty')!)).toBe('Nenhum serviço encontrado.');
      expect(textOf(root.querySelector('[role="status"]')!)).toBe('Nenhum serviço encontrado.');
    });

    it('tells the screen reader how many results are left', async () => {
      const { root, open, type } = await render(SIX);

      await open();
      expect(textOf(root.querySelector('[role="status"]')!)).toBe('6 resultados');
      await type('pint');
      expect(textOf(root.querySelector('[role="status"]')!)).toBe('1 resultado');
    });

    it('chooses the first result with Enter: type "pint" and Enter gives Pintura', async () => {
      const { host, panel, search, open, type, press } = await render(SIX);

      await open();
      await type('pint');
      await press('Enter', search()!);

      expect(host.value()).toBe('pintura');
      expect(panel()).toBeNull();
    });

    it('moves among the results with the arrows, and Enter chooses the active one', async () => {
      const { host, search, rows, open, type, press } = await render(SIX);

      await open();
      await type('ica'); // Elétrica e Hidráulica
      expect(rows()).toHaveLength(2);
      await press('ArrowDown', search()!);
      await press('Enter', search()!);

      expect(host.value()).toBe('hidraulica');
    });

    it('leaves Home, End and Space to the text', async () => {
      const { search, open, press } = await render(SIX);

      await open();
      for (const key of ['Home', 'End', ' ']) {
        const event = await press(key, search()!);
        expect(event.defaultPrevented).toBe(false);
      }
    });

    it('closes with Escape and gives the focus back to the field', async () => {
      const { panel, trigger, search, open, press } = await render(SIX);

      await open();
      await press('Escape', search()!);

      expect(panel()).toBeNull();
      expect(document.activeElement).toBe(trigger());
    });

    it('starts empty again every time the list opens', async () => {
      const { search, open, type, press, trigger } = await render(SIX);

      await open();
      await type('pint');
      await press('Escape', search()!);
      await open();

      expect(search()!.value).toBe('');
      expect(trigger().getAttribute('aria-expanded')).toBe('true');
    });

    it('lets a mouse click land on the search box (the list does not steal the focus from it)', async () => {
      const { search, open } = await render(SIX);

      await open();
      const down = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
      search()!.dispatchEvent(down);

      expect(down.defaultPrevented).toBe(false);
    });
  });

  it('tells the screen reader that the field has a problem, and which', async () => {
    const { fixture, trigger } = await render();
    expect(trigger().getAttribute('aria-invalid')).toBeNull();
    expect(trigger().getAttribute('aria-describedby')).toBeNull();

    fixture.componentInstance.problem.set('service-problem');
    await fixture.whenStable();

    expect(trigger().getAttribute('aria-invalid')).toBe('true');
    expect(trigger().getAttribute('aria-describedby')).toBe('service-problem');
    expect(trigger().classList.contains('invalid')).toBe(true);
  });
});
