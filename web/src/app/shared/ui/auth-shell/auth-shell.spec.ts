import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthShell } from './auth-shell';
import { AuthStep } from './auth-step';
import { StepHeading } from './step-heading';

@Component({
  imports: [AuthShell, AuthStep, StepHeading],
  template: `
    <zf-auth-shell [showBack]="showBack()" (back)="backs = backs + 1">
      <zf-auth-step (submitted)="submits = submits + 1">
        <zf-step-heading title="Entre ou crie sua conta">Digite seu celular.</zf-step-heading>
        <input aria-label="campo" />
        <button zfActions id="go" type="submit">Ir</button>
        <a zfActions id="help" href="#">Ajuda</a>
      </zf-auth-step>
    </zf-auth-shell>
  `,
})
class Host {
  readonly showBack = signal(false);
  backs = 0;
  submits = 0;
}

describe('AuthShell', () => {
  const render = async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return { fixture, host: fixture.componentInstance, root: fixture.nativeElement as HTMLElement };
  };

  it('writes the page title as the only h1 of the step', async () => {
    const { root } = await render();

    expect(root.querySelectorAll('h1')).toHaveLength(1);
    expect(root.querySelector('h1')?.textContent).toBe('Entre ou crie sua conta');
    expect(root.querySelector('h1 + p')?.textContent.trim()).toBe('Digite seu celular.');
  });

  it('shows the three reasons to trust on the dark panel', async () => {
    const { root } = await render();
    const titles = [...root.querySelectorAll('aside li > span:last-child > span:first-child')].map(
      (title) => title.textContent,
    );

    expect(root.querySelector('aside h2')?.textContent.trim()).toBe(
      'O serviço que você precisa, com quem você pode confiar.',
    );
    expect(titles).toEqual(['Profissionais verificados', 'Pagamento protegido', 'Garantia Zelafy']);
  });

  it('links the logo and "Voltar ao início" of the web header to the home page', async () => {
    const { root } = await render();
    const header = root.querySelector('header')!;

    expect(
      header.querySelector('a[aria-label="Zelafy, voltar ao início"]')?.getAttribute('href'),
    ).toBe('/');
    expect(header.querySelector('a[zfButton]')?.textContent).toBe('Voltar ao início');
    expect(header.querySelector('a[zfButton]')?.getAttribute('href')).toBe('/');
  });

  it('shows the logo at the top of the mobile page by default', async () => {
    const { root } = await render();
    const top = root.querySelector('div.md\\:hidden')!;

    expect(top.querySelector('zf-logo')).not.toBeNull();
    expect(top.querySelector('button')).toBeNull();
  });

  it('swaps the logo for the back button on mobile and tells the page when it is pressed', async () => {
    const { fixture, host, root } = await render();
    host.showBack.set(true);
    await fixture.whenStable();
    const top = root.querySelector('div.md\\:hidden')!;
    const back = top.querySelector('button')!;

    expect(top.querySelector('zf-logo')).toBeNull();
    expect(back.getAttribute('aria-label')).toBe('Voltar');
    back.click();
    expect(host.backs).toBe(1);
  });

  it('puts the actions in their own bar, after the content', async () => {
    const { root } = await render();
    const bar = root.querySelector('form > div:last-child')!;

    expect([...bar.children].map((child) => child.id)).toEqual(['go', 'help']);
    expect(root.querySelector('form > div:first-child input')).not.toBeNull();
    expect(bar.querySelector('input')).toBeNull();
  });

  it('sends the step without reloading the page when the form is submitted', async () => {
    const { host, root } = await render();
    const form = root.querySelector('form')!;
    const event = new Event('submit', { cancelable: true });

    form.dispatchEvent(event);

    expect(event.defaultPrevented).toBe(true);
    expect(host.submits).toBe(1);
  });

  it('submits the step when the action button is pressed', async () => {
    const { host, root } = await render();

    root.querySelector<HTMLButtonElement>('#go')!.click();

    expect(host.submits).toBe(1);
  });
});
