import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../testing/auth-store-fake';
import { CATALOG, servicesOf } from '../../../testing/catalog-fakes';
import { ServicePicker } from './service-picker';

@Component({
  imports: [ServicePicker],
  template: `
    <h2 id="title">Que serviços você faz?</h2>
    <zf-service-picker labelledBy="title" [categories]="categories" [(value)]="chosen" />
  `,
})
class Host {
  readonly categories = CATALOG.categories;
  readonly chosen = signal<readonly string[]>([]);
}

describe('ServicePicker', () => {
  const render = async (chosen: readonly string[] = []) => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.chosen.set(chosen);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const find = (selector: string, name: string): HTMLInputElement =>
      [...root.querySelectorAll(`${selector} label`)]
        .find((label) => textOf(label) === name)!
        .querySelector('input')!;
    return {
      root,
      chosen: () => fixture.componentInstance.chosen(),
      groups: () => [...root.querySelectorAll('h3')].map(textOf),
      category: async (name: string): Promise<void> => {
        find('zf-option-cards', name).click();
        await fixture.whenStable();
      },
      service: async (name: string): Promise<void> => {
        find('zf-pill-checks', name).click();
        await fixture.whenStable();
      },
      isMarked: (name: string) => find('zf-option-cards', name).checked,
    };
  };

  it('starts with the categories only', async () => {
    const { root, groups } = await render();

    expect(root.querySelectorAll('zf-option-cards label')).toHaveLength(6);
    expect(groups()).toEqual([]);
    expect(textOf(root)).not.toContain('Já marcamos tudo');
  });

  it('marks all the services of a category when it is chosen, and shows them to take out', async () => {
    const picker = await render();

    await picker.category('Elétrica');

    expect(picker.chosen()).toEqual(servicesOf('electrical'));
    expect(picker.groups()).toEqual(['Elétrica']);
    expect(textOf(picker.root)).toContain('Já marcamos tudo. Tire o que você não faz.');
  });

  it('keeps what was taken out of a category when another one is chosen', async () => {
    const picker = await render();
    await picker.category('Elétrica');
    await picker.service('Chuveiro');

    await picker.category('Pintura');

    expect(picker.chosen()).toEqual([
      'electrical-outlets-and-switches',
      'electrical-light-fixtures',
      'electrical-panel',
      ...servicesOf('painting'),
    ]);
  });

  it('gives the codes in the order of the catalog, whatever the order of the choices', async () => {
    const picker = await render();
    await picker.category('Pintura');
    await picker.category('Ar-condicionado');

    expect(picker.chosen()).toEqual(servicesOf('air-conditioning', 'painting'));
  });

  it('takes the category out with its last service', async () => {
    const picker = await render(['painting-doors-and-windows']);
    expect(picker.isMarked('Pintura')).toBe(true);

    await picker.service('Portas e janelas');

    expect(picker.chosen()).toEqual([]);
    expect(picker.isMarked('Pintura')).toBe(false);
    expect(picker.groups()).toEqual([]);
  });

  it('takes all the services out with the category', async () => {
    const picker = await render(['electrical-shower', 'plumbing-leaks']);

    await picker.category('Elétrica');

    expect(picker.chosen()).toEqual(['plumbing-leaks']);
  });

  it('names each group of services by its category', async () => {
    const { root } = await render(['electrical-shower']);
    const group = root.querySelector('zf-pill-checks')!;

    expect(group.getAttribute('aria-labelledby')).toBe('group-electrical');
    expect(textOf(root.querySelector('#group-electrical')!)).toBe('Elétrica');
  });
});
