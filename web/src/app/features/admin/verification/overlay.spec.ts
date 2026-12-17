import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Overlay } from './overlay';

@Component({
  imports: [Overlay],
  template: `
    <button id="opener" type="button">Abrir</button>
    @if (open()) {
      <zf-overlay labelledBy="t" (dismissed)="closed = closed + 1">
        <h2 id="t">Título</h2>
        <button id="first" type="button">Primeiro</button>
        <button id="skipped" type="button" disabled>Desligado</button>
        <button id="last" type="button">Último</button>
      </zf-overlay>
    }
  `,
})
class Host {
  readonly open = signal(false);
  closed = 0;
}

describe('Overlay', () => {
  let fixture: ReturnType<typeof TestBed.createComponent<Host>>;
  let host: Host;

  const el = (selector: string): HTMLElement | null => document.body.querySelector(selector);
  const settle = (): Promise<void> => fixture.whenStable();

  const show = async (): Promise<void> => {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await settle();
    el('#opener')!.focus();
    host.open.set(true);
    await settle();
  };

  const press = (key: string, shiftKey = false): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key, shiftKey, bubbles: true, cancelable: true });
    (document.activeElement ?? document.body).dispatchEvent(event);
    return event;
  };

  afterEach(() => {
    (fixture.nativeElement as HTMLElement).remove();
    document.body.style.overflow = '';
  });

  it('is a modal dialog named by its title', async () => {
    await show();

    const dialog = el('[role="dialog"]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(dialog.getAttribute('aria-labelledby')).toBe('t');
    expect(dialog.textContent).toContain('Título');
  });

  it('puts the focus on the window itself, so the title is read first', async () => {
    await show();

    expect(document.activeElement).toBe(el('[role="dialog"]'));
  });

  it('does not take the focus away from something inside that already has it', async () => {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    await settle();
    host.open.set(true);
    fixture.detectChanges();
    el('#first')!.focus();
    await settle();

    expect(document.activeElement).toBe(el('#first'));
  });

  it('asks to close with Escape', async () => {
    await show();

    const event = press('Escape');

    expect(host.closed).toBe(1);
    expect(event.defaultPrevented).toBe(true);
  });

  it('asks to close with a tap on the dim background, but not with a tap inside the window', async () => {
    await show();

    el('#first')!.click();
    expect(host.closed).toBe(0);

    el('[role="dialog"]')!.parentElement!.click();
    expect(host.closed).toBe(1);
  });

  it('keeps Tab inside: after the last control it goes back to the first, and the other way round', async () => {
    await show();

    el('#last')!.focus();
    expect(press('Tab').defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(el('#first'));

    expect(press('Tab', true).defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(el('#last'));
  });

  it('lets Tab walk on inside, and ignores the disabled control', async () => {
    await show();
    el('#first')!.focus();

    expect(press('Tab').defaultPrevented).toBe(false);
    expect(el('#skipped')!.hasAttribute('disabled')).toBe(true);
  });

  it('sends Shift+Tab from the window itself to the last control', async () => {
    await show();

    expect(document.activeElement).toBe(el('[role="dialog"]'));
    expect(press('Tab', true).defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(el('#last'));
  });

  it('keeps the Tab on the window when there is nothing inside to reach', async () => {
    await show();
    for (const button of document.body.querySelectorAll('zf-overlay button')) {
      button.setAttribute('disabled', '');
    }

    expect(press('Tab').defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(el('[role="dialog"]'));
  });

  it('ignores other keys', async () => {
    await show();

    expect(press('a').defaultPrevented).toBe(false);
    expect(host.closed).toBe(0);
  });

  it('stops the page behind from scrolling while it is open, and gives the scroll back on close', async () => {
    document.body.style.overflow = 'auto';
    await show();
    expect(document.body.style.overflow).toBe('hidden');

    host.open.set(false);
    await settle();

    expect(document.body.style.overflow).toBe('auto');
  });

  it('gives the focus back to what opened it', async () => {
    await show();

    host.open.set(false);
    await settle();

    expect(document.activeElement).toBe(el('#opener'));
  });
});
