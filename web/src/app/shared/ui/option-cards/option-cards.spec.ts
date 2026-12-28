import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CardOption, OptionCards } from './option-cards';

const OPTIONS: readonly CardOption[] = [
  { value: 'air', label: 'Ar-condicionado', icon: 'air-conditioner' },
  { value: 'repairs', label: 'Reparos gerais', icon: 'toolbox' },
  { value: 'electric', label: 'Elétrica', icon: 'bolt' },
];

@Component({
  imports: [OptionCards],
  template: `
    <h2 id="title">Que serviços você faz?</h2>
    <zf-option-cards
      labelledBy="title"
      [describedBy]="describedBy()"
      [single]="single()"
      [columns]="columns()"
      [options]="options()"
      [(value)]="chosen"
    />
  `,
})
class Host {
  readonly options = signal<readonly CardOption[]>(OPTIONS);
  readonly single = signal(false);
  readonly columns = signal(false);
  readonly chosen = signal<readonly string[]>([]);
  readonly describedBy = signal<string | null>(null);
}

describe('OptionCards', () => {
  const render = async (chosen: readonly string[] = []) => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.chosen.set(chosen);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const settle = async (): Promise<void> => {
      fixture.detectChanges();
      await fixture.whenStable();
    };
    return {
      fixture,
      host: fixture.componentInstance,
      root,
      settle,
      cards: () => [...root.querySelectorAll<HTMLLabelElement>('label.card')],
      boxes: () => [...root.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')],
    };
  };

  afterEach(() => {
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  it('shows one card per option, in order, each with its icon and its name', async () => {
    const { cards } = await render();

    expect(cards().map((card) => card.textContent.trim())).toEqual([
      'Ar-condicionado',
      'Reparos gerais',
      'Elétrica',
    ]);
    expect(cards().every((card) => card.querySelector('zf-icon.icon') !== null)).toBe(true);
  });

  it('is a group named by the heading of the section, and described by what the page says', async () => {
    const { root, host, settle } = await render();
    const group = root.querySelector('zf-option-cards')!;

    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-labelledby')).toBe('title');
    expect(group.getAttribute('aria-describedby')).toBeNull();

    host.describedBy.set('hint problem');
    await settle();

    expect(group.getAttribute('aria-describedby')).toBe('hint problem');
  });

  it('makes each card a real checkbox, so the screen reader says "marked" and the space bar works', async () => {
    const { boxes, cards } = await render(['repairs']);

    expect(boxes().map((box) => box.checked)).toEqual([false, true, false]);
    expect(boxes().every((box) => cards().some((card) => card.contains(box)))).toBe(true);
  });

  it('marks the cards that came chosen, with the check circle, and leaves the others plain', async () => {
    const { cards } = await render(['air', 'electric']);

    expect(cards().map((card) => card.classList.contains('selected'))).toEqual([true, false, true]);
    expect(cards().map((card) => card.querySelector('.mark') !== null)).toEqual([
      true,
      false,
      true,
    ]);
  });

  it('marks a card when it is clicked and tells the owner, in the order of the options', async () => {
    const { host, boxes, cards, settle } = await render();

    boxes()[2].click();
    await settle();
    boxes()[0].click();
    await settle();

    expect(host.chosen()).toEqual(['air', 'electric']);
    expect(cards()[0].classList.contains('selected')).toBe(true);
    expect(cards()[1].classList.contains('selected')).toBe(false);
  });

  it('unmarks a card that was marked', async () => {
    const { host, boxes, cards, settle } = await render(['air', 'repairs']);

    boxes()[0].click();
    await settle();

    expect(host.chosen()).toEqual(['repairs']);
    expect(cards()[0].querySelector('.mark')).toBeNull();
  });

  it('follows the owner when the choice changes from outside', async () => {
    const { host, boxes, settle } = await render();

    host.chosen.set(['electric']);
    await settle();

    expect(boxes().map((box) => box.checked)).toEqual([false, false, true]);
  });

  it('drops a code that is not an option the first time the choice changes', async () => {
    const { host, boxes, settle } = await render(['old', 'air']);

    boxes()[1].click();
    await settle();

    expect(host.chosen()).toEqual(['air', 'repairs']);
  });

  describe('when only one option can be chosen', () => {
    const renderSingle = async (chosen: readonly string[] = []) => {
      const view = await render(chosen);
      view.host.single.set(true);
      await view.settle();
      return {
        ...view,
        radios: () => [...view.root.querySelectorAll<HTMLInputElement>('input[type="radio"]')],
      };
    };

    it('is a group of real radio buttons that belong together', async () => {
      const { root, radios, boxes } = await renderSingle(['repairs']);
      const group = root.querySelector('zf-option-cards')!;

      expect(group.getAttribute('role')).toBe('radiogroup');
      expect(group.classList.contains('stacked')).toBe(true);
      expect(boxes()).toHaveLength(0);
      expect(radios().map((radio) => radio.checked)).toEqual([false, true, false]);
      expect(new Set(radios().map((radio) => radio.name)).size).toBe(1);
    });

    it('is in columns on the web only when the page asks for them', async () => {
      const { root, host, settle } = await renderSingle();

      host.columns.set(true);
      await settle();

      expect(root.querySelector('zf-option-cards')!.classList.contains('stacked')).toBe(false);
    });

    it('changes the choice instead of adding to it', async () => {
      const { host, cards, radios, settle } = await renderSingle(['air']);

      radios()[2].click();
      await settle();

      expect(host.chosen()).toEqual(['electric']);
      expect(cards().map((card) => card.classList.contains('selected'))).toEqual([
        false,
        false,
        true,
      ]);
    });

    it('does not need an icon in the card', async () => {
      const { host, root, settle } = await renderSingle();

      host.options.set([{ value: 'shower', label: 'Chuveiro' }]);
      await settle();

      expect(root.querySelector('label zf-icon')).toBeNull();
      expect(root.querySelector('label')?.textContent.trim()).toBe('Chuveiro');
    });
  });
});
