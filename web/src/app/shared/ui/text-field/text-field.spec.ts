import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { formatPhone } from '../../util/phone';
import { TextField } from './text-field';

@Component({
  imports: [TextField],
  template: `
    <zf-text-field
      label="Celular"
      prefix="+55"
      type="tel"
      inputmode="tel"
      autocomplete="tel-national"
      placeholder="(47) 99999-9999"
      describedBy="problem"
      [invalid]="invalid()"
      [formatter]="format"
      [autofocus]="autofocus()"
      [(value)]="value"
    />
  `,
})
class Host {
  readonly field = viewChild.required(TextField);
  readonly value = signal('');
  readonly invalid = signal(false);
  readonly autofocus = signal(false);
  readonly format = formatPhone;
}

describe('TextField', () => {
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
    return { fixture, host: fixture.componentInstance, root, input, type };
  };

  it('ties the label to the input', async () => {
    const { root, input } = await render();
    const label = root.querySelector('label')!;

    expect(label.textContent).toBe('Celular');
    expect(label.getAttribute('for')).toBe(input.id);
    expect(input.id).not.toBe('');
  });

  it('passes the attributes of a phone field to the input', async () => {
    const { input } = await render();

    expect(input.type).toBe('tel');
    expect(input.getAttribute('inputmode')).toBe('tel');
    expect(input.getAttribute('autocomplete')).toBe('tel-national');
    expect(input.getAttribute('placeholder')).toBe('(47) 99999-9999');
  });

  it('shows the fixed prefix', async () => {
    const { root } = await render();

    expect(root.querySelector('.prefix')?.textContent).toBe('+55');
  });

  it('masks what is typed and updates the value', async () => {
    const { host, input, type } = await render();

    await type('47988887766');

    expect(input.value).toBe('(47) 98888-7766');
    expect(host.value()).toBe('(47) 98888-7766');
  });

  it('puts the mask back in the field when it refuses what was typed', async () => {
    const { input, type, host } = await render();
    await type('(47) 9');

    await type('(47) 9x');

    expect(input.value).toBe('(47) 9');
    expect(host.value()).toBe('(47) 9');
  });

  it('shows a value that comes from outside', async () => {
    const { fixture, host, input } = await render();

    host.value.set('(11) 99999-0000');
    await fixture.whenStable();

    expect(input.value).toBe('(11) 99999-0000');
  });

  it('marks the field as invalid and points to the problem text', async () => {
    const { fixture, host, input } = await render();
    expect(input.getAttribute('aria-invalid')).toBeNull();

    host.invalid.set(true);
    await fixture.whenStable();

    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(input.getAttribute('aria-describedby')).toBe('problem');
    expect((fixture.nativeElement as HTMLElement).querySelector('.box')?.classList).toContain(
      'invalid',
    );
  });

  it('shows the focus border while the input has focus', async () => {
    const { fixture, root, input } = await render();
    const box = root.querySelector('.box')!;

    input.dispatchEvent(new Event('focus'));
    await fixture.whenStable();
    expect(box.classList).toContain('focus');

    input.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
    expect(box.classList).not.toContain('focus');
  });

  it('focuses itself when asked to, once the page is drawn', async () => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.autofocus.set(true);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();

    expect(document.activeElement).toBe(
      (fixture.nativeElement as HTMLElement).querySelector('input'),
    );
    (fixture.nativeElement as HTMLElement).remove();
  });

  it('leaves the focus alone when not asked', async () => {
    const { root, input } = await render();
    document.body.appendChild(root);

    expect(document.activeElement).not.toBe(input);
    root.remove();
  });

  it('can be focused from outside', async () => {
    const { host, root, input } = await render();
    document.body.appendChild(root);

    host.field().focus();

    expect(document.activeElement).toBe(input);
    root.remove();
  });
});
