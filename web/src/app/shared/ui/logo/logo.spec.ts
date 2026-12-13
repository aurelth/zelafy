import { TestBed } from '@angular/core/testing';
import { Logo } from './logo';

describe('Logo', () => {
  const render = async (): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Logo);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is announced as "Zelafy", once, and not read letter by letter', async () => {
    const element = await render();

    expect(element.getAttribute('role')).toBe('img');
    expect(element.getAttribute('aria-label')).toBe('Zelafy');
    expect(element.querySelector('.wordmark')?.getAttribute('aria-hidden')).toBe('true');
    expect(element.querySelector('.mark')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('draws the Z of the approved logo', async () => {
    const element = await render();
    const svg = element.querySelector('svg')!;
    const path = svg.querySelector('path')!;

    expect(svg.getAttribute('viewBox')).toBe('0 0 24 24');
    expect(path.getAttribute('d')).toBe('M6 6.5h12L6 17.5h12');
    expect(svg.getAttribute('stroke-width')).toBe('2.6');
    expect(svg.getAttribute('stroke-linecap')).toBe('round');
    expect(svg.getAttribute('stroke-linejoin')).toBe('round');
  });

  it('writes the name in lowercase', async () => {
    const element = await render();

    expect(element.querySelector('.wordmark')?.textContent).toBe('zelafy');
  });

  it('has the yellow dot', async () => {
    const element = await render();

    expect(element.querySelector('.dot')).not.toBeNull();
  });
});
