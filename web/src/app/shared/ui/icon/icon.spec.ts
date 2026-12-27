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

  const draw = async (name: IconName): Promise<(string | null)[]> =>
    [
      ...(
        await render((host) => {
          host.name = name;
        })
      ).querySelectorAll('path'),
    ].map((path) => path.getAttribute('d'));

  it('is hidden from screen readers: the text next to it says everything', async () => {
    const element = await render();

    expect(element.querySelector('zf-icon')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('draws the paths of the approved alert icon', async () => {
    const element = await render();
    const paths = [...element.querySelectorAll('path')].map((path) => path.getAttribute('d'));

    expect(paths).toEqual(['M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z', 'M12 8v5', 'M12 16.5v.01']);
  });

  it('draws the approved moon of the theme button', async () => {
    const element = await render((host) => {
      host.name = 'moon';
    });

    expect([...element.querySelectorAll('path')].map((path) => path.getAttribute('d'))).toEqual([
      'M20.2 14.6A8.6 8.6 0 0 1 9.4 3.8a8.6 8.6 0 1 0 10.8 10.8z',
    ]);
  });

  it('draws the approved sun of the theme button: a circle and eight short rays', async () => {
    const element = await render((host) => {
      host.name = 'sun';
    });
    const paths = [...element.querySelectorAll('path')].map((path) => path.getAttribute('d'));

    expect(paths[0]).toBe('M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8z');
    expect(paths.slice(1)).toEqual([
      'M12 2.8v2',
      'M12 19.2v2',
      'M2.8 12h2',
      'M19.2 12h2',
      'M5.5 5.5l1.4 1.4',
      'M17.1 17.1l1.4 1.4',
      'M5.5 18.5l1.4-1.4',
      'M17.1 6.9l1.4-1.4',
    ]);
  });

  it('draws the approved chevrons: down to open, up to close, right to go', async () => {
    expect(await draw('chevron-down')).toEqual(['M6 9l6 6 6-6']);
    expect(await draw('chevron-up')).toEqual(['M6 15l6-6 6 6']);
    expect(await draw('chevron-right')).toEqual(['M9 6l6 6-6 6']);
    expect(await draw('chevron-left')).toEqual(['M15 6l-6 6 6 6']);
  });

  it('draws the approved icons of the documents and the Profile states with the paths of the boards', async () => {
    expect(await draw('upload')).toEqual(['M12 16V5M7.5 9.5L12 5l4.5 4.5M5 19h14']);
    expect(await draw('clock')).toEqual(['M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z', 'M12 7v5l3 2']);
    expect(await draw('x')).toEqual(['M6 6l12 12', 'M18 6L6 18']);
    expect(await draw('shield')).toEqual([
      'M12 3l7 3v5c0 4.5-3 8-7 10-4-2-7-5.5-7-10V6z',
      'M9 12l2 2 4-4',
    ]);
    expect(await draw('shield')).not.toEqual(await draw('shield-check'));
  });

  it('draws the icons of the admin boards with the paths of the approved boards', async () => {
    expect(await draw('pay')).toEqual(['M3 6h18v12H3z', 'M3 10h18']);
    expect(await draw('warning')).toEqual(['M12 4l9 16H3z', 'M12 10v4', 'M12 17.2v.1']);
    expect(await draw('layers')).toEqual(['M12 3l9 5-9 5-9-5z', 'M3 13l9 5 9-5']);
    expect(await draw('menu')).toEqual(['M4 7h16M4 12h16M4 17h16']);
    expect(await draw('id-back')).toEqual(['M3 6h18v12H3z', 'M3 10h18', 'M6.5 14h6M6.5 16.2h3.5']);
    expect(await draw('residence')).toEqual(['M3 11l9-8 9 8', 'M5 10v10h14V10', 'M10 20v-5h4v5']);
    expect(await draw('expand')).toEqual(['M14 4h6v6', 'M10 20H4v-6', 'M20 4l-7 7', 'M4 20l7-7']);
    expect(await draw('refresh')).toEqual(['M20 11a8 8 0 1 0-2.3 5.7', 'M20 5v6h-6']);
  });

  it('draws the icons an admin can choose for a new category with the paths of the approved boards', async () => {
    expect(await draw('leaf')).toEqual([
      'M20 4c-9 0-14 4-14 10a6 6 0 0 0 6 6c6 0 8-6 8-16z',
      'M4 21c2-5 5-8 10-11',
    ]);
    expect((await draw('truck')).slice(0, 2)).toEqual(['M2 6h12v10H2z', 'M14 10h4l3 3v3h-7z']);
    expect((await draw('bricks'))[0]).toBe('M3 5h18v14H3z');
    expect(await draw('window')).toEqual(['M4 4h16v16H4z', 'M12 4v16M4 12h16']);
  });

  it('draws the four rounded squares of the grid icon, one in each corner', async () => {
    const starts = (await draw('grid')).map((d) =>
      /^M([\d.]+) ([\d.]+)/.exec(d ?? '')?.slice(1, 3),
    );

    expect(starts).toEqual([
      ['5.5', '4'],
      ['15', '4'],
      ['5.5', '13.5'],
      ['15', '13.5'],
    ]);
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
    ['chevron-left', 1],
    ['pencil', 2],
    ['alert', 3],
    ['check-circle', 2],
    ['check', 1],
    ['shield-check', 2],
    ['lock', 2],
    ['document', 4],
    ['moon', 1],
    ['sun', 9],
    ['chevron-down', 1],
    ['chevron-up', 1],
    ['chevron-right', 1],
    ['user', 2],
    ['logout', 3],
    ['bell', 2],
    ['search', 2],
    ['home', 2],
    ['orders', 4],
    ['messages', 1],
    ['air-conditioner', 5],
    ['toolbox', 4],
    ['cleaning', 3],
    ['bolt', 1],
    ['faucet', 5],
    ['paint-roller', 3],
    ['upload', 1],
    ['clock', 2],
    ['image', 3],
    ['x', 2],
    ['pin', 2],
    ['shield', 2],
    ['grid', 4],
    ['pay', 2],
    ['warning', 3],
    ['layers', 2],
    ['menu', 1],
    ['id-front', 4],
    ['id-back', 3],
    ['selfie', 2],
    ['residence', 3],
    ['expand', 4],
    ['refresh', 2],
  ])('draws %s with %i path(s)', async (name, count) => {
    const element = await render((host) => {
      host.name = name;
    });

    expect(element.querySelectorAll('path')).toHaveLength(count);
  });
});
