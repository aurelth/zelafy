import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CheckList, CheckOption } from './check-list';

const OPTIONS: readonly CheckOption[] = [
  { value: 'blumenau', label: 'Blumenau' },
  { value: 'joinville', label: 'Joinville' },
  { value: 'itajai', label: 'Itajaí' },
];

@Component({
  imports: [CheckList],
  template: `
    <h2 id="title">Onde você atende?</h2>
    <zf-check-list
      labelledBy="title"
      [describedBy]="describedBy()"
      [options]="options"
      [(value)]="chosen"
    />
  `,
})
class Host {
  readonly options = OPTIONS;
  readonly chosen = signal<readonly string[]>([]);
  readonly describedBy = signal<string | null>(null);
}

describe('CheckList', () => {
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
      host: fixture.componentInstance,
      root,
      settle,
      rows: () => [...root.querySelectorAll<HTMLLabelElement>('label.row')],
      boxes: () => [...root.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')],
    };
  };

  afterEach(() => {
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  it('shows one row per option, in order, with the name of the city', async () => {
    const { rows } = await render();

    expect(rows().map((row) => row.textContent.trim())).toEqual([
      'Blumenau',
      'Joinville',
      'Itajaí',
    ]);
  });

  it('is a group named by the heading of the section, and described by what the page says', async () => {
    const { root, host, settle } = await render();
    const group = root.querySelector('zf-check-list')!;

    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-labelledby')).toBe('title');
    expect(group.getAttribute('aria-describedby')).toBeNull();

    host.describedBy.set('hint problem');
    await settle();

    expect(group.getAttribute('aria-describedby')).toBe('hint problem');
  });

  it('makes each row a real checkbox, so the screen reader says "marked" and the space bar works', async () => {
    const { boxes, rows } = await render(['joinville']);

    expect(boxes().map((box) => box.checked)).toEqual([false, true, false]);
    expect(boxes().every((box) => rows().some((row) => row.contains(box)))).toBe(true);
  });

  it('draws the check only in the boxes that are marked, and writes those names in bold', async () => {
    const { rows } = await render(['blumenau', 'itajai']);

    expect(rows().map((row) => row.querySelector('.box zf-icon') !== null)).toEqual([
      true,
      false,
      true,
    ]);
    expect(rows().map((row) => row.classList.contains('checked'))).toEqual([true, false, true]);
  });

  it('hides the drawn box from the screen reader: the real checkbox speaks for it', async () => {
    const { rows } = await render();

    expect(
      rows().every((row) => row.querySelector('.box')!.getAttribute('aria-hidden') === 'true'),
    ).toBe(true);
  });

  it('marks a row when it is clicked and tells the owner, in the order of the options', async () => {
    const { host, boxes, rows, settle } = await render();

    boxes()[2].click();
    await settle();
    boxes()[0].click();
    await settle();

    expect(host.chosen()).toEqual(['blumenau', 'itajai']);
    expect(rows()[0].classList.contains('checked')).toBe(true);
    expect(rows()[1].classList.contains('checked')).toBe(false);
  });

  it('unmarks a row that was marked', async () => {
    const { host, boxes, rows, settle } = await render(['blumenau', 'joinville']);

    boxes()[0].click();
    await settle();

    expect(host.chosen()).toEqual(['joinville']);
    expect(rows()[0].querySelector('.box zf-icon')).toBeNull();
  });

  it('follows the owner when the choice changes from outside', async () => {
    const { host, boxes, settle } = await render();

    host.chosen.set(['itajai']);
    await settle();

    expect(boxes().map((box) => box.checked)).toEqual([false, false, true]);
  });

  it('drops a code that is not an option the first time the choice changes', async () => {
    const { host, boxes, settle } = await render(['old', 'blumenau']);

    boxes()[1].click();
    await settle();

    expect(host.chosen()).toEqual(['blumenau', 'joinville']);
  });
});
