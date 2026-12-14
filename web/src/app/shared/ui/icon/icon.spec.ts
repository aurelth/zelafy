import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Icon, IconName } from './icon';

@Component({
  imports: [Icon],
  template: `<zf-icon [name]="name" [size]="size" [strokeWidth]="strokeWidth" />`,
})
class Host {
  name: IconName = 'alert';
  size = 20;
  strokeWidth = 1.9;
}

describe('Icon', () => {
  const render = async (setup: (host: Host) => void = () => undefined): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    setup(fixture.componentInstance);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is hidden from screen readers: the text next to it says everything', async () => {
    const element = await render();

    expect(element.querySelector('zf-icon')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('draws the paths of the approved alert icon', async () => {
    const element = await render();
    const paths = [...element.querySelectorAll('path')].map((path) => path.getAttribute('d'));

    expect(paths).toEqual(['M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z', 'M12 8v5', 'M12 16.5v.01']);
  });

  it('uses the prototype stroke: round ends, current color, 24 viewBox', async () => {
    const svg = (await render()).querySelector('svg')!;

    expect(svg.getAttribute('viewBox')).toBe('0 0 24 24');
    expect(svg.getAttribute('fill')).toBe('none');
    expect(svg.getAttribute('stroke')).toBe('currentColor');
    expect(svg.getAttribute('stroke-linecap')).toBe('round');
    expect(svg.getAttribute('stroke-linejoin')).toBe('round');
    expect(svg.getAttribute('stroke-width')).toBe('1.9');
    expect(svg.getAttribute('width')).toBe('20');
  });

  it('takes size and stroke width from the inputs', async () => {
    const svg = (
      await render((host) => {
        host.size = 14;
        host.strokeWidth = 3;
        host.name = 'check';
      })
    ).querySelector('svg')!;

    expect(svg.getAttribute('width')).toBe('14');
    expect(svg.getAttribute('height')).toBe('14');
    expect(svg.getAttribute('stroke-width')).toBe('3');
    expect(svg.querySelector('path')?.getAttribute('d')).toBe('M5.5 12.5l4.5 4.5 8.5-9.5');
  });

  it.each<[IconName, number]>([
    ['arrow-left', 1],
    ['alert', 3],
    ['check-circle', 2],
    ['check', 1],
    ['shield-check', 2],
    ['lock', 2],
    ['document', 4],
  ])('draws %s with %i path(s)', async (name, count) => {
    const element = await render((host) => {
      host.name = name;
    });

    expect(element.querySelectorAll('path')).toHaveLength(count);
  });
});
