import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TextArea } from './text-area';

@Component({
  imports: [TextArea],
  template: `
    <zf-text-area
      label="Descrição"
      placeholder="Ex.: 8 anos de experiência"
      [maxlength]="maxlength()"
      [invalid]="invalid()"
      [describedBy]="describedBy()"
      [(value)]="value"
    />
    <zf-text-area label="Outra" [(value)]="other" />
  `,
})
class Host {
  readonly value = signal('');
  readonly other = signal('');
  readonly maxlength = signal<number | null>(300);
  readonly invalid = signal(false);
  readonly describedBy = signal<string | null>(null);
}

describe('TextArea', () => {
  const render = async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const settle = async (): Promise<void> => {
      fixture.detectChanges();
      await fixture.whenStable();
    };
    const area = () => root.querySelector<HTMLTextAreaElement>('textarea')!;
    return {
      host: fixture.componentInstance,
      root,
      settle,
      area,
      counter: () => root.querySelector('.counter'),
      type: async (text: string): Promise<void> => {
        area().value = text;
        area().dispatchEvent(new Event('input'));
        await settle();
      },
    };
  };

  afterEach(() => {
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  it('ties the label to the box, so a click on the label puts the cursor in it', async () => {
    const { root, area } = await render();
    const label = root.querySelector('label')!;

    expect(label.textContent.trim()).toBe('Descrição');
    expect(label.htmlFor).toBe(area().id);
    expect(area().id).not.toBe('');
  });

  it('gives each text area its own id', async () => {
    const { root } = await render();

    const [first, second] = [...root.querySelectorAll('textarea')];

    expect(first.id).not.toBe(second.id);
  });

  it('shows the placeholder and the limit, and starts empty', async () => {
    const { area } = await render();

    expect(area().getAttribute('placeholder')).toBe('Ex.: 8 anos de experiência');
    expect(area().getAttribute('maxlength')).toBe('300');
    expect(area().value).toBe('');
  });

  it('passes what is typed to the owner, with the line breaks', async () => {
    const { host, type } = await render();

    await type('Instalo split.\nAtendo aos sábados.');

    expect(host.value()).toBe('Instalo split.\nAtendo aos sábados.');
  });

  it('shows what the owner writes', async () => {
    const { host, area, settle } = await render();

    host.value.set('Texto que já estava salvo');
    await settle();

    expect(area().value).toBe('Texto que já estava salvo');
  });

  it('counts the characters under the box: "N de M caracteres"', async () => {
    const { counter, type } = await render();
    expect(counter()!.textContent.trim()).toBe('0 de 300 caracteres');

    await type('Olá, tudo bem?');
    expect(counter()!.textContent.trim()).toBe('14 de 300 caracteres');

    await type('');
    expect(counter()!.textContent.trim()).toBe('0 de 300 caracteres');
  });

  it('counts the way the API does, in the units of "length" (an accent in one piece is one)', async () => {
    const { counter, type } = await render();

    await type('ação');

    expect(counter()!.textContent.trim()).toBe('4 de 300 caracteres');
  });

  it('counts every character the browser counts toward the limit, spaces and line breaks included', async () => {
    const { counter, type } = await render();

    await type('  ab \n');

    expect(counter()!.textContent.trim()).toBe('6 de 300 caracteres');
  });

  it('has no counter and no limit when it has no maximum', async () => {
    const { host, area, counter, settle } = await render();

    host.maxlength.set(null);
    await settle();

    expect(counter()).toBeNull();
    expect(area().getAttribute('maxlength')).toBeNull();
    expect(area().getAttribute('aria-describedby')).toBeNull();
  });

  it('reads the counter to the screen reader together with the error, when there is one', async () => {
    const { host, area, counter, settle } = await render();
    expect(area().getAttribute('aria-describedby')).toBe(counter()!.id);

    host.describedBy.set('about-problem');
    await settle();

    expect(area().getAttribute('aria-describedby')).toBe(`about-problem ${counter()!.id}`);
  });

  it('marks the box and tells the screen reader when it is invalid, and not otherwise', async () => {
    const { host, root, area, settle } = await render();
    const box = () => root.querySelector('.box')!;
    expect(area().getAttribute('aria-invalid')).toBeNull();
    expect(box().classList.contains('invalid')).toBe(false);

    host.invalid.set(true);
    await settle();

    expect(area().getAttribute('aria-invalid')).toBe('true');
    expect(box().classList.contains('invalid')).toBe(true);
  });
});
