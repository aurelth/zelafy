import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IconName } from '../icon/icon';
import { Chip, ChipTone } from './chip';

@Component({ imports: [Chip], template: `<zf-chip [tone]="tone" [icon]="icon">3 fotos</zf-chip>` })
class Host {
  tone: ChipTone = 'soft';
  icon: IconName | null = null;
}

describe('Chip', () => {
  const render = async (tone?: ChipTone, icon: IconName | null = null): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    if (tone) {
      fixture.componentInstance.tone = tone;
    }
    fixture.componentInstance.icon = icon;
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('zf-chip')!;
  };

  it('shows its text on one line, as a pill that cannot be clicked', async () => {
    const chip = await render();

    expect(chip.textContent).toBe('3 fotos');
    for (const name of ['inline-flex', 'whitespace-nowrap', 'font-bold']) {
      expect(chip.classList.contains(name)).toBe(true);
    }
    expect(chip.getAttribute('tabindex')).toBeNull();
    expect(chip.querySelector('svg')).toBeNull();
  });

  it('of a state has an icon too, so that the color is not the only sign', async () => {
    const chip = await render('danger', 'x');

    expect(chip.querySelector('zf-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(chip.textContent.trim()).toBe('3 fotos');
  });

  it.each([
    ['soft', 'bg-chip', 'h-8'],
    ['accent', 'bg-accent', 'h-[26px]'],
    ['badge', 'bg-accent', 'h-[30px]'],
    ['info', 'bg-info', 'h-[26px]'],
    ['waiting', 'bg-waiting', 'h-[26px]'],
    ['verified', 'bg-verified', 'h-[26px]'],
    ['danger', 'bg-danger-soft', 'h-[26px]'],
    ['neutral', 'bg-chip', 'h-[26px]'],
  ] as const)('has the %s look', async (tone, color, height) => {
    const chip = await render(tone);

    expect(chip.classList.contains(color)).toBe(true);
    expect(chip.classList.contains(height)).toBe(true);
  });
});
