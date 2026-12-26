import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Chip, ChipTone } from './chip';

@Component({ imports: [Chip], template: `<zf-chip [tone]="tone">3 fotos</zf-chip>` })
class Host {
  tone: ChipTone = 'soft';
}

describe('Chip', () => {
  const render = async (tone?: ChipTone): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    if (tone) {
      fixture.componentInstance.tone = tone;
    }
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
  });

  it.each([
    ['soft', 'bg-chip', 'h-8'],
    ['accent', 'bg-accent', 'h-[26px]'],
    ['badge', 'bg-accent', 'h-[30px]'],
    ['info', 'bg-info', 'h-[26px]'],
    ['verified', 'bg-verified', 'h-[26px]'],
  ] as const)('has the %s look', async (tone, color, height) => {
    const chip = await render(tone);

    expect(chip.classList.contains(color)).toBe(true);
    expect(chip.classList.contains(height)).toBe(true);
  });
});
