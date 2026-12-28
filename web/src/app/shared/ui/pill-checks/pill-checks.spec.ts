import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PillChecks } from './pill-checks';

@Component({
  imports: [PillChecks],
  template: `
    <h3 id="title">Elétrica</h3>
    <zf-pill-checks
      labelledBy="title"
      [single]="single()"
      [describedBy]="problem()"
      [options]="options"
      [(value)]="chosen"
    />
  `,
})
class Host {
  readonly options = [
    { value: 'shower', label: 'Chuveiro' },
    { value: 'lights', label: 'Luminárias' },
    { value: 'panel', label: 'Quadro de energia' },
  ];
  readonly single = signal(false);
  readonly problem = signal<string | null>(null);
  readonly chosen = signal<readonly string[]>(['lights']);
}

describe('PillChecks', () => {
  const render = async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      host: fixture.componentInstance,
      group: root.querySelector('zf-pill-checks')!,
      labels: [...root.querySelectorAll('label')],
      boxes: [...root.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')],
    };
  };

  it('is a group named by its title, with one real checkbox for each option', async () => {
    const { group, labels, boxes } = await render();

    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-labelledby')).toBe('title');
    expect(labels.map((label) => label.textContent.trim())).toEqual([
      'Chuveiro',
      'Luminárias',
      'Quadro de energia',
    ]);
    expect(boxes.map((box) => box.checked)).toEqual([false, true, false]);
  });

  it('shows the check mark only on what is chosen, not only the color', async () => {
    const { labels } = await render();

    expect(labels.map((label) => label.querySelector('zf-icon') !== null)).toEqual([
      false,
      true,
      false,
    ]);
  });

  it('gives the chosen codes in the order of the options, and takes one out when touched again', async () => {
    const { fixture, host, boxes } = await render();

    boxes[2].click();
    boxes[0].click();
    await fixture.whenStable();
    expect(host.chosen()).toEqual(['shower', 'lights', 'panel']);

    boxes[1].click();
    await fixture.whenStable();
    expect(host.chosen()).toEqual(['shower', 'panel']);
  });

  it('with `single` is a group of radio buttons: another choice takes the place of the first, with no check mark', async () => {
    const { fixture, host, group } = await render();
    host.single.set(true);
    host.problem.set('wrong');
    await fixture.whenStable();
    const radios = [...group.querySelectorAll<HTMLInputElement>('input[type="radio"]')];

    expect(group.getAttribute('role')).toBe('radiogroup');
    expect(group.getAttribute('aria-describedby')).toBe('wrong');
    expect(new Set(radios.map((radio) => radio.name)).size).toBe(1);

    radios[2].click();
    await fixture.whenStable();
    expect(host.chosen()).toEqual(['panel']);
    expect(group.querySelector('zf-icon')).toBeNull();
  });
});
