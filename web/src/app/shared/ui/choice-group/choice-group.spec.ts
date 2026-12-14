import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ChoiceGroup, ChoiceOption } from './choice-group';

const OPTIONS: ChoiceOption[] = [
  {
    value: 'client',
    title: 'Quero contratar serviços',
    description: 'Peça orçamentos e pague com proteção.',
  },
  {
    value: 'professional',
    title: 'Quero oferecer serviços',
    description: 'Receba pedidos de clientes perto de você.',
  },
];

@Component({
  imports: [ChoiceGroup],
  template: `<zf-choice-group
    label="Como você vai usar o Zelafy?"
    [options]="options"
    [(value)]="value"
  />`,
})
class Host {
  readonly options = OPTIONS;
  readonly value = signal<string | null>('client');
}

describe('ChoiceGroup', () => {
  const render = async (initial: string | null = 'client') => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.value.set(initial);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const cards = () => [...root.querySelectorAll<HTMLButtonElement>('button')];
    const press = async (key: string, index = 0): Promise<void> => {
      cards()[index].dispatchEvent(
        new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }),
      );
      await fixture.whenStable();
    };
    return { fixture, host: fixture.componentInstance, root, cards, press };
  };

  afterEach(() => {
    document.body.innerHTML = '';
  });

  it('is a radio group named by its visible label', async () => {
    const { root } = await render();
    const group = root.querySelector('zf-choice-group')!;
    const legend = root.querySelector('.legend')!;

    expect(group.getAttribute('role')).toBe('radiogroup');
    expect(group.getAttribute('aria-labelledby')).toBe(legend.id);
    expect(legend.textContent).toBe('Como você vai usar o Zelafy?');
  });

  it('shows the title and the description of each option as a radio button', async () => {
    const { cards } = await render();

    expect(cards().map((card) => card.getAttribute('role'))).toEqual(['radio', 'radio']);
    expect(cards()[0].textContent).toContain('Quero contratar serviços');
    expect(cards()[0].textContent).toContain('Peça orçamentos e pague com proteção.');
    expect(cards()[1].textContent).toContain('Quero oferecer serviços');
  });

  it('marks the selected option, with the check inside its dot', async () => {
    const { cards } = await render('professional');

    expect(cards().map((card) => card.getAttribute('aria-checked'))).toEqual(['false', 'true']);
    expect(cards()[1].classList).toContain('selected');
    expect(cards()[1].querySelector('path')).not.toBeNull();
    expect(cards()[0].querySelector('path')).toBeNull();
  });

  it('selects the option that was clicked', async () => {
    const { fixture, host, cards } = await render();

    cards()[1].click();
    await fixture.whenStable();

    expect(host.value()).toBe('professional');
    expect(cards()[1].getAttribute('aria-checked')).toBe('true');
  });

  it('puts only the selected card in the Tab order', async () => {
    const { cards } = await render('professional');

    expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['-1', '0']);
  });

  it('puts the first card in the Tab order when nothing is selected', async () => {
    const { cards } = await render(null);

    expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['0', '-1']);
  });

  it.each(['ArrowDown', 'ArrowRight'])(
    'moves to the next option with %s and focuses it',
    async (key) => {
      const { host, cards, press } = await render('client');

      await press(key, 0);

      expect(host.value()).toBe('professional');
      expect(document.activeElement).toBe(cards()[1]);
    },
  );

  it.each(['ArrowUp', 'ArrowLeft'])('moves to the previous option with %s', async (key) => {
    const { host, cards, press } = await render('professional');

    await press(key, 1);

    expect(host.value()).toBe('client');
    expect(document.activeElement).toBe(cards()[0]);
  });

  it('wraps around at both ends', async () => {
    const { host, press } = await render('professional');

    await press('ArrowDown', 1);
    expect(host.value()).toBe('client');

    await press('ArrowUp', 0);
    expect(host.value()).toBe('professional');
  });

  it('ignores other keys, so Tab and typing keep working', async () => {
    const { host, press } = await render('client');

    await press('Tab', 0);
    await press('a', 0);

    expect(host.value()).toBe('client');
  });
});
