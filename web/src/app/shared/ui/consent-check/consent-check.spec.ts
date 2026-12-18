import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../../testing/auth-store-fake';
import { ConsentCheck } from './consent-check';

@Component({
  imports: [ConsentCheck],
  template: `
    <zf-consent-check [(checked)]="checked" note="Guardamos a versão e a data." [problem]="problem">
      Li e aceito os <a href="/termos">Termos</a>.
    </zf-consent-check>
  `,
})
class Host {
  checked = false;
  problem: string | null = null;
}

describe('ConsentCheck', () => {
  const render = async (
    setup: (host: Host) => void = () => undefined,
  ): Promise<{ element: HTMLElement; host: Host; settle: () => Promise<void> }> => {
    const fixture = TestBed.createComponent(Host);
    setup(fixture.componentInstance);
    await fixture.whenStable();
    return {
      element: fixture.nativeElement as HTMLElement,
      host: fixture.componentInstance,
      settle: async () => {
        fixture.detectChanges();
        await fixture.whenStable();
      },
    };
  };

  const box = (element: HTMLElement) =>
    element.querySelector<HTMLInputElement>('input[type="checkbox"]')!;

  it('has a real checkbox named by the sentence and described by the note', async () => {
    const { element } = await render();
    const check = box(element);

    expect(check.checked).toBe(false);
    expect(textOf(element.querySelector(`label[for="${check.id}"]`)!)).toBe(
      'Li e aceito os Termos.',
    );
    expect(textOf(element.querySelector(`#${check.getAttribute('aria-describedby')}`)!)).toBe(
      'Guardamos a versão e a data.',
    );
    expect(check.getAttribute('aria-invalid')).toBeNull();
  });

  it('is ticked and unticked by the box, telling the page', async () => {
    const { element, host, settle } = await render();

    box(element).click();
    await settle();
    expect(host.checked).toBe(true);
    expect(element.querySelector('zf-icon[name="check"]')).not.toBeNull();

    box(element).click();
    await settle();
    expect(host.checked).toBe(false);
    expect(element.querySelector('zf-icon[name="check"]')).toBeNull();
  });

  it('starts ticked when the page says so', async () => {
    const { element } = await render((host) => (host.checked = true));

    expect(box(element).checked).toBe(true);
  });

  it('gives the box a 44 px touch area', async () => {
    const { element } = await render();

    expect(box(element).parentElement!.classList.contains('size-11')).toBe(true);
  });

  it('hides the drawn box from the screen reader, which uses the real one', async () => {
    const { element } = await render();

    expect(element.querySelector('span[aria-hidden="true"]')).not.toBeNull();
  });

  it('shows the reason, in red and announced, when the page passes a problem', async () => {
    const { element } = await render((host) => (host.problem = 'Marque a caixa para continuar.'));
    const alert = element.querySelector('[role="alert"]')!;

    expect(textOf(alert)).toBe('Marque a caixa para continuar.');
    expect(box(element).getAttribute('aria-invalid')).toBe('true');
    expect(box(element).getAttribute('aria-describedby')).toContain(alert.id);
    expect(element.querySelector('.border-danger')).not.toBeNull();
  });

  it('shows no error when there is no problem', async () => {
    const { element } = await render();

    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.querySelector('.border-danger')).toBeNull();
  });
});
