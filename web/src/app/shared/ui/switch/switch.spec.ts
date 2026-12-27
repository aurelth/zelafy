import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Switch } from './switch';

@Component({
  imports: [Switch],
  template: `<zf-switch label="Atender em Blumenau" [checked]="on()" (flipped)="asked = $event" />`,
})
class Host {
  readonly on = signal(false);
  asked: boolean | null = null;
}

describe('Switch', () => {
  const render = async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button')!;
    return { fixture, host: fixture.componentInstance, button };
  };

  it('is a switch with the name of what it turns on, that does not send a form', async () => {
    const { button } = await render();

    expect(button.getAttribute('role')).toBe('switch');
    expect(button.getAttribute('aria-label')).toBe('Atender em Blumenau');
    expect(button.type).toBe('button');
  });

  it('shows what is in force, and only asks for the change: who decides is the page', async () => {
    const { fixture, host, button } = await render();
    expect(button.getAttribute('aria-checked')).toBe('false');

    button.click();
    await fixture.whenStable();
    expect(host.asked).toBe(true);
    expect(button.getAttribute('aria-checked')).toBe('false');

    host.on.set(true);
    await fixture.whenStable();
    expect(button.getAttribute('aria-checked')).toBe('true');
    button.click();
    expect(host.asked).toBe(false);
  });
});
