import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { FaqItem, FaqList } from './faq-list';

const ITEMS: readonly FaqItem[] = [
  { question: 'Primeira?', answer: 'Resposta da primeira.' },
  { question: 'Segunda?', answer: 'Resposta da segunda.' },
  { question: 'Terceira?', answer: 'Resposta da terceira.' },
];

@Component({
  imports: [FaqList],
  template: `<zf-faq-list [items]="items" [openFirst]="openFirst" />`,
})
class Host {
  items = ITEMS;
  openFirst = true;
}

describe('FaqList', () => {
  const render = async (openFirst = true): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.openFirst = openFirst;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('lists every question with its answer', async () => {
    const list = await render();

    expect([...list.querySelectorAll('summary')].map(textOf)).toEqual(
      ITEMS.map((item) => item.question),
    );
    expect([...list.querySelectorAll('details p')].map(textOf)).toEqual(
      ITEMS.map((item) => item.answer),
    );
  });

  it('opens only the first question, so the list is not just a column of titles', async () => {
    const list = await render();

    expect([...list.querySelectorAll('details')].map((details) => details.open)).toEqual([
      true,
      false,
      false,
    ]);
  });

  it('can keep everything closed, for the second column of a list split in two', async () => {
    const list = await render(false);

    expect([...list.querySelectorAll('details')].some((details) => details.open)).toBe(false);
  });

  it('is made of native details, so the keyboard and the screen reader work as in the browser', async () => {
    const list = await render();

    for (const details of list.querySelectorAll('details')) {
      expect(details.querySelector(':scope > summary')).not.toBeNull();
    }
    expect(list.querySelectorAll('summary zf-icon[name="chevron-down"]')).toHaveLength(3);
    expect(list.querySelectorAll('[role="button"], [tabindex]')).toHaveLength(0);
  });

  it('keeps each question tall enough to touch (44 px)', async () => {
    const summary = (await render()).querySelector('summary')!;

    expect(summary.classList.contains('min-h-11')).toBe(true);
  });
});
