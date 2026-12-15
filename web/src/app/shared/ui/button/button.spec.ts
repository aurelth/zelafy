import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Button, ButtonVariant } from './button';

@Component({
  imports: [Button],
  template: `
    <button zfButton id="plain" type="button">Confirmar</button>
    <button [zfButton]="variant" id="chosen" type="button">Voltar</button>
    <a zfButton="link" id="anchor" href="#">Ajuda</a>
  `,
})
class Host {
  variant: ButtonVariant = 'outline';
}

describe('Button', () => {
  const render = async (variant: ButtonVariant = 'outline'): Promise<HTMLElement> => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.variant = variant;
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  it('is the primary button when no variant is given', async () => {
    const element = await render();

    expect(element.querySelector('#plain')?.getAttribute('data-variant')).toBe('primary');
  });

  it('takes the variant from the attribute', async () => {
    const element = await render('square');

    expect(element.querySelector('#chosen')?.getAttribute('data-variant')).toBe('square');
    expect(element.querySelector('#anchor')?.getAttribute('data-variant')).toBe('link');
  });

  it('has the compact variant: the filled button of the header and of the home', async () => {
    const element = await render('compact');

    expect(element.querySelector('#chosen')?.getAttribute('data-variant')).toBe('compact');
  });

  it('stays the native element: a button is a button and a link is a link', async () => {
    const element = await render();

    expect(element.querySelector('#plain')?.tagName).toBe('BUTTON');
    expect(element.querySelector('#anchor')?.tagName).toBe('A');
    expect(element.querySelector('#plain')?.textContent).toBe('Confirmar');
  });
});
