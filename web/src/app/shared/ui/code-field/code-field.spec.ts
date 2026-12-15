import { jest } from '@jest/globals';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CodeField, CodeFieldStatus } from './code-field';

@Component({
  imports: [CodeField],
  template: `
    <zf-code-field
      [status]="status()"
      [autofocus]="autofocus()"
      describedBy="problem"
      [(value)]="value"
      (completed)="done.push($event)"
    />
  `,
})
class Host {
  readonly field = viewChild.required(CodeField);
  readonly value = signal('');
  readonly status = signal<CodeFieldStatus>('idle');
  readonly autofocus = signal(false);
  readonly done: string[] = [];
}

describe('CodeField', () => {
  const render = async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const input = root.querySelector('input')!;
    const type = async (text: string): Promise<void> => {
      input.value = text;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };
    const boxes = () => [...root.querySelectorAll('.box')];
    return { fixture, host: fixture.componentInstance, root, input, type, boxes };
  };

  it('is one real input with the attributes that make SMS autofill and the numeric keyboard work', async () => {
    const { root, input } = await render();

    expect(root.querySelectorAll('input')).toHaveLength(1);
    expect(input.getAttribute('autocomplete')).toBe('one-time-code');
    expect(input.getAttribute('inputmode')).toBe('numeric');
    expect(input.getAttribute('pattern')).toBe('[0-9]*');
    expect(input.getAttribute('maxlength')).toBe('6');
    expect(input.getAttribute('aria-label')).toBe('Código de 6 dígitos');
  });

  it('draws six boxes and hides them from screen readers (the input speaks for them)', async () => {
    const { root, boxes } = await render();

    expect(boxes()).toHaveLength(6);
    expect(root.querySelector('.boxes')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('shows each typed digit in its box', async () => {
    const { type, boxes } = await render();

    await type('482');

    expect(boxes().map((box) => box.textContent.trim())).toEqual(['4', '8', '2', '', '', '']);
  });

  it('keeps only digits, at most six', async () => {
    const { type, input, host } = await render();

    await type('48a2-7 19999');

    expect(input.value).toBe('482719');
    expect(host.value()).toBe('482719');
  });

  it('accepts a pasted code with spaces', async () => {
    const { type, host } = await render();

    await type('482 719');

    expect(host.value()).toBe('482719');
  });

  it('announces the code only when the six digits are in', async () => {
    const { type, host } = await render();

    await type('48271');
    expect(host.done).toEqual([]);

    await type('482719');
    expect(host.done).toEqual(['482719']);
  });

  it('shows the caret in the next box while focused', async () => {
    const { fixture, input, type, boxes } = await render();
    await type('48');

    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();

    const withCaret = boxes().flatMap((box, index) => (box.querySelector('.caret') ? [index] : []));
    expect(withCaret).toEqual([2]);
  });

  it('shows no caret without focus', async () => {
    const { boxes } = await render();

    expect(boxes().some((box) => box.querySelector('.caret'))).toBe(false);
  });

  it('shows no caret when all six digits are in', async () => {
    const { fixture, input, type, boxes } = await render();
    await type('482719');

    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();

    expect(boxes().some((box) => box.querySelector('.caret'))).toBe(false);
  });

  it('never gives the box of the turn a highlight class (no blue border on focus)', async () => {
    const { fixture, input, type, boxes } = await render();
    await type('48');

    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();

    expect(boxes().every((box) => box.className === 'box')).toBe(true);
  });

  it('marks every box as wrong and shows no caret in the error state', async () => {
    const { fixture, host, input, type, boxes } = await render();
    await type('482719');
    host.status.set('error');
    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();

    expect(boxes().every((box) => box.classList.contains('error'))).toBe(true);
    expect(boxes().some((box) => box.querySelector('.caret'))).toBe(false);
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(input.getAttribute('aria-describedby')).toBe('problem');
  });

  it('turns the boxes pale and the input off in the expired state', async () => {
    const { fixture, host, input, boxes } = await render();

    host.status.set('expired');
    await fixture.whenStable();

    expect(boxes().every((box) => box.classList.contains('expired'))).toBe(true);
    expect(input.disabled).toBe(true);
    expect(input.getAttribute('aria-invalid')).toBeNull();
  });

  it('selects the digits on focus, so the next one typed replaces a wrong code', async () => {
    const { fixture, input, type } = await render();
    await type('482719');
    const select = jest.spyOn(input, 'select');

    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();

    expect(select).toHaveBeenCalledTimes(1);
  });

  it('shows a value that comes from outside (cleared after a failure)', async () => {
    const { fixture, host, input, type } = await render();
    await type('482719');

    host.value.set('');
    await fixture.whenStable();

    expect(input.value).toBe('');
  });

  it('focuses itself when asked to', async () => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.autofocus.set(true);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();

    expect(document.activeElement).toBe(
      (fixture.nativeElement as HTMLElement).querySelector('input'),
    );
    (fixture.nativeElement as HTMLElement).remove();
  });

  it('can be focused from outside', async () => {
    const { host, root, input } = await render();
    document.body.appendChild(root);

    host.field().focus();

    expect(document.activeElement).toBe(input);
    root.remove();
  });
});
