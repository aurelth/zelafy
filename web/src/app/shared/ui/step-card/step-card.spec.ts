import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { StepCard } from './step-card';

@Component({
  imports: [StepCard],
  template: `
    <zf-step-card [number]="3" title="Pague pelo app" text="O valor fica guardado.">
      <span class="example">R$ 380 guardado</span>
    </zf-step-card>
  `,
})
class Host {}

describe('StepCard', () => {
  const render = async (): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('has the number, the title as a heading and the text', async () => {
    const card = await render();

    expect(textOf(card.querySelector('h3')!)).toBe('Pague pelo app');
    expect(textOf(card.querySelector('p')!)).toBe('O valor fica guardado.');
    const bubble = card.querySelector('span[aria-hidden="true"]:not(.example)')!;
    expect(textOf(bubble)).toBe('3');
  });

  it('draws the example inside a panel the screen reader skips', async () => {
    const example = (await render()).querySelector('.example')!;
    const panel = example.parentElement!;

    expect(panel.getAttribute('aria-hidden')).toBe('true');
    expect(textOf(example)).toBe('R$ 380 guardado');
  });

  it('fills the height of its cell, so the cards of a row have the same height', async () => {
    const card = (await render()).querySelector('zf-step-card')!;

    expect(card.classList.contains('h-full')).toBe(true);
    expect(card.firstElementChild!.classList.contains('h-full')).toBe(true);
  });
});
