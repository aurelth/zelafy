import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { BenefitCard } from './benefit-card';

@Component({
  imports: [BenefitCard],
  template: `<zf-benefit-card
    title="Sem pagar por contato"
    text="Só ganha quando você ganha."
    [level]="level"
  />`,
})
class Host {
  level: 3 | 4 = 4;
}

describe('BenefitCard', () => {
  const render = async (level: 3 | 4 = 4): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.level = level;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('shows the title and the text', async () => {
    const card = await render();

    expect(textOf(card.querySelector('h4')!)).toBe('Sem pagar por contato');
    expect(textOf(card.querySelector('p')!)).toBe('Só ganha quando você ganha.');
  });

  it('puts the title at the level the page needs, so the headings never skip one', async () => {
    const three = await render(3);

    expect(textOf(three.querySelector('h3')!)).toBe('Sem pagar por contato');
    expect(three.querySelector('h4')).toBeNull();
  });

  it('hides the little yellow bar from screen readers', async () => {
    const card = await render();

    expect(card.querySelector('span[aria-hidden="true"]')).not.toBeNull();
  });
});
