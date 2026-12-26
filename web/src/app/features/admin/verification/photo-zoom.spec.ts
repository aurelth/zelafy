import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DocumentType } from '../../atender/professional-profile.models';
import { PhotoZoom, ZoomPhoto } from './photo-zoom';

const PHOTOS: readonly ZoomPhoto[] = [
  { type: 'id-front', title: 'Frente', meta: 'f.jpg · 1 MB', photo: ready('front') },
  { type: 'id-back', title: 'Verso', meta: null, photo: ready('back') },
  { type: 'selfie', title: 'Selfie', meta: 's.jpg · 2 MB', photo: { state: 'loading' } },
  { type: 'proof-of-address', title: 'Comprovante', meta: 'c.png', photo: { state: 'failed' } },
];

function ready(name: string): ZoomPhoto['photo'] {
  return { state: 'ready', url: `blob:${name}` };
}

@Component({
  imports: [PhotoZoom],
  template: `
    @if (open()) {
      <zf-photo-zoom
        [photos]="photos()"
        [current]="current()"
        (picked)="current.set($event)"
        (retry)="retried.push($event)"
        (closed)="open.set(false)"
      />
    }
  `,
})
class Host {
  readonly open = signal(true);
  readonly photos = signal(PHOTOS);
  readonly current = signal<DocumentType>('id-front');
  readonly retried: DocumentType[] = [];
}

/** O espaço da foto nos testes: 800 x 600 na posição (100, 50), com uma foto de 1600 x 1200 (cabe inteira, exata). */
const BOX = { left: 100, top: 50, width: 800, height: 600 };
const CENTER = { x: 500, y: 350 };

const LAYOUT: readonly [object, string, number][] = [
  [HTMLElement.prototype, 'clientWidth', BOX.width],
  [HTMLElement.prototype, 'clientHeight', BOX.height],
  [HTMLImageElement.prototype, 'naturalWidth', 1600],
  [HTMLImageElement.prototype, 'naturalHeight', 1200],
];

describe('PhotoZoom', () => {
  let fixture: ReturnType<typeof TestBed.createComponent<Host>>;
  let host: Host;
  let captured: number[];

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const el = (selector: string): HTMLElement | null => root().querySelector<HTMLElement>(selector);
  const button = (label: string): HTMLElement => el(`button[aria-label="${label}"]`)!;
  const stage = (): HTMLElement => el('[data-stage]')!;
  const fitButton = (): HTMLElement =>
    [...root().querySelectorAll('button')].find((b) => b.textContent.includes('Ajustar à tela'))!;
  const transform = (): string => stage().querySelector('img')!.style.transform;
  const percent = (): string => el('[aria-label="Zoom"] span')!.textContent.trim();
  const title = (): string => el('#zoom-title')!.textContent.trim();
  const settle = (): Promise<void> => fixture.whenStable();

  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle();
  };

  const key = async (name: string, init: KeyboardEventInit = {}): Promise<KeyboardEvent> => {
    const event = new KeyboardEvent('keydown', {
      key: name,
      bubbles: true,
      cancelable: true,
      ...init,
    });
    el('[role="dialog"]')!.dispatchEvent(event);
    await settle();
    return event;
  };

  const pointer = async (
    type: 'down' | 'move' | 'up' | 'cancel',
    x: number,
    y: number,
    { id = 1, at = 0, button: which = 0 } = {},
  ): Promise<void> => {
    const event = new MouseEvent(`pointer${type}`, {
      bubbles: true,
      clientX: x,
      clientY: y,
      button: which,
    });
    Object.defineProperties(event, {
      pointerId: { value: id },
      isPrimary: { value: id === 1 },
      timeStamp: { value: at },
    });
    stage().dispatchEvent(event);
    await settle();
  };

  const tap = async (x: number, y: number, at: number): Promise<void> => {
    await pointer('down', x, y, { at });
    await pointer('up', x, y, { at });
  };

  const wheel = async (init: WheelEventInit): Promise<WheelEvent> => {
    const event = new WheelEvent('wheel', { bubbles: true, cancelable: true, ...init });
    stage().dispatchEvent(event);
    await settle();
    return event;
  };

  const restore: (() => void)[] = [];

  beforeEach(async () => {
    for (const [target, name, value] of LAYOUT) {
      const own = Object.getOwnPropertyDescriptor(target, name);
      Object.defineProperty(target, name, { configurable: true, get: () => value });
      restore.push(() => {
        if (own) {
          Object.defineProperty(target, name, own);
        } else {
          Reflect.deleteProperty(target, name);
        }
      });
    }
    captured = [];
    HTMLElement.prototype.setPointerCapture = (id) => captured.push(id);
    restore.push(() => {
      Reflect.deleteProperty(HTMLElement.prototype, 'setPointerCapture');
    });

    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    document.body.appendChild(root());
    await settle();
    stage().getBoundingClientRect = () => BOX as DOMRect;
  });

  afterEach(() => {
    root().remove();
    document.body.style.overflow = '';
    restore.splice(0).forEach((undo) => {
      undo();
    });
  });

  describe('the window', () => {
    it('is a dialog named by the document, with its place and its file', () => {
      expect(el('[role="dialog"]')!.getAttribute('aria-labelledby')).toBe('zoom-title');
      expect(title()).toBe('Frente');
      expect(el('#zoom-title + span')!.textContent.trim()).toBe('1 de 4 · f.jpg · 1 MB');
      expect(stage().querySelector('img')!.getAttribute('src')).toBe('blob:front');
      expect(stage().querySelector('img')!.alt).toBe('Frente');
    });

    it('closes with the X and with Escape', async () => {
      await click(button('Fechar'));
      expect(el('[role="dialog"]')).toBeNull();

      host.open.set(true);
      await settle();
      await key('Escape');
      expect(el('[role="dialog"]')).toBeNull();
    });
  });

  describe('going from one document to another', () => {
    it('goes forward and back, and around the ends', async () => {
      await click(button('Próxima foto'));
      expect(title()).toBe('Verso');
      expect(el('#zoom-title + span')!.textContent.trim()).toBe('2 de 4');

      await click(button('Foto anterior'));
      await click(button('Foto anterior'));
      expect(title()).toBe('Comprovante');

      await click(button('Próxima foto'));
      expect(title()).toBe('Frente');
    });

    it('goes with the arrow keys while the photo is whole', async () => {
      expect((await key('ArrowRight')).defaultPrevented).toBe(true);
      expect(title()).toBe('Verso');
      await key('ArrowLeft');
      expect(title()).toBe('Frente');
    });

    it('has a miniature of each one, with the open one marked, and an icon for what did not load', async () => {
      const items = [...root().querySelectorAll('[aria-label="Documentos"] button')];
      expect(items.map((b) => b.getAttribute('aria-label'))).toEqual([
        'Ver: Frente',
        'Ver: Verso',
        'Ver: Selfie',
        'Ver: Comprovante',
      ]);
      expect(items.map((b) => b.getAttribute('aria-current'))).toEqual(['true', null, null, null]);
      expect(items.map((b) => b.querySelector('img')?.getAttribute('src') ?? null)).toEqual([
        'blob:front',
        'blob:back',
        null,
        null,
      ]);

      await click(button('Ver: Verso'));
      expect(title()).toBe('Verso');
      expect(button('Ver: Verso').getAttribute('aria-current')).toBe('true');
    });

    it('shows the next photo whole again', async () => {
      await click(button('Aumentar'));
      await click(button('Próxima foto'));

      expect(percent()).toBe('100%');
      expect(transform()).toBe('translate(0px, 0px) scale(1)');
    });

    it('says a photo is still loading, with nothing to zoom', async () => {
      await click(button('Ver: Selfie'));

      expect(el('[data-stage]')).toBeNull();
      expect(el('[role="status"]')!.textContent).toContain('Carregando a foto…');
      await click(button('Aumentar'));
      expect(percent()).toBe('100%');
      expect(button('Aumentar').getAttribute('aria-disabled')).toBe('true');
    });

    it('offers to load again the photo that failed', async () => {
      await click(button('Ver: Comprovante'));

      const again = [...root().querySelectorAll('button')].find((b) =>
        b.textContent.includes('Não carregou. Tentar de novo'),
      )!;
      await click(again);

      expect(host.retried).toEqual(['proof-of-address']);
    });
  });

  describe('zoom by the buttons and the keyboard', () => {
    it('starts whole, with nothing to shrink', () => {
      expect(percent()).toBe('100%');
      expect(button('Diminuir').getAttribute('aria-disabled')).toBe('true');
      expect(fitButton().getAttribute('aria-disabled')).toBe('true');
      expect(button('Aumentar').getAttribute('aria-disabled')).toBeNull();
      expect(stage().classList.contains('cursor-zoom-in')).toBe(true);
    });

    it('goes up by 50% to 400%, and down again', async () => {
      const seen: string[] = [];
      for (let i = 0; i < 7; i++) {
        await click(button('Aumentar'));
        seen.push(percent());
      }
      expect(seen).toEqual(['150%', '200%', '250%', '300%', '350%', '400%', '400%']);
      expect(button('Aumentar').getAttribute('aria-disabled')).toBe('true');

      await click(button('Diminuir'));
      expect(percent()).toBe('350%');
      expect(transform()).toContain('scale(3.5)');
    });

    it('goes back to the whole photo with "Ajustar à tela"', async () => {
      await click(button('Aumentar'));
      await click(fitButton());

      expect(percent()).toBe('100%');
    });

    it('obeys "+", "=", "-" and "0"', async () => {
      await key('+');
      await key('=');
      expect(percent()).toBe('200%');
      await key('-');
      expect(percent()).toBe('150%');
      expect((await key('0')).defaultPrevented).toBe(true);
      expect(percent()).toBe('100%');
    });

    it.each(['ctrlKey', 'metaKey', 'altKey'])(
      'leaves the shortcuts of the browser alone (%s)',
      async (modifier) => {
        const event = await key('+', { [modifier]: true });

        expect(event.defaultPrevented).toBe(false);
        expect(percent()).toBe('100%');
      },
    );

    it('ignores the other keys', async () => {
      expect((await key('a')).defaultPrevented).toBe(false);
      expect((await key('ArrowDown')).defaultPrevented).toBe(false);
      expect(title()).toBe('Frente');
    });

    it('walks over the enlarged photo with the arrows, instead of changing it', async () => {
      await key('+');
      await key('ArrowRight');
      await key('ArrowDown');
      expect(transform()).toBe('translate(-60px, -60px) scale(1.5)');

      await key('ArrowLeft');
      await key('ArrowUp');
      expect(transform()).toBe('translate(0px, 0px) scale(1.5)');
      expect(title()).toBe('Frente');
    });
  });

  describe('wheel', () => {
    it('zooms where the mouse is and does not scroll the page', async () => {
      const event = await wheel({ deltaY: -200, clientX: CENTER.x + 100, clientY: CENTER.y });

      expect(event.defaultPrevented).toBe(true);
      expect(percent()).toBe('149%');
      // O ponto a 100 px do centro fica no lugar: a foto anda para a esquerda.
      expect(transform()).toMatch(/^translate\(-49\.18\d*px, 0px\)/);
    });

    it('counts lines as pixels, and zooms out', async () => {
      await wheel({ deltaY: -10, deltaMode: 1, clientX: CENTER.x, clientY: CENTER.y });
      expect(percent()).toBe('138%');

      await wheel({ deltaY: 400, clientX: CENTER.x, clientY: CENTER.y });
      expect(percent()).toBe('100%');
    });

    it('goes faster with two fingers on the touchpad', async () => {
      await wheel({ deltaY: -50, ctrlKey: true, clientX: CENTER.x, clientY: CENTER.y });

      expect(percent()).toBe('165%');
    });
  });

  describe('dragging', () => {
    it('moves the enlarged photo with the finger, up to its edge', async () => {
      await click(button('Aumentar'));
      await click(button('Aumentar'));

      await pointer('down', 300, 300);
      expect(captured).toEqual([1]);
      expect(stage().classList.contains('cursor-grabbing')).toBe(true);
      await pointer('move', 350, 280);
      expect(transform()).toBe('translate(50px, -20px) scale(2)');
      await pointer('move', 3000, 280);
      expect(transform()).toBe('translate(400px, -20px) scale(2)');

      await pointer('up', 3000, 280);
      expect(stage().classList.contains('cursor-grab')).toBe(true);
      await pointer('move', 300, 300);
      expect(transform()).toBe('translate(400px, -20px) scale(2)');
    });

    it('does not move the whole photo', async () => {
      await pointer('down', 300, 300);
      await pointer('move', 500, 400);

      expect(transform()).toBe('translate(0px, 0px) scale(1)');
    });

    it('ignores the other buttons of the mouse', async () => {
      await click(button('Aumentar'));
      await pointer('down', 300, 300, { button: 2 });
      await pointer('move', 350, 300);

      expect(captured).toEqual([]);
      expect(transform()).toBe('translate(0px, 0px) scale(1.5)');
    });

    it('brings the photo back inside when the screen gets bigger', async () => {
      await click(button('Aumentar'));
      await pointer('down', 300, 300);
      await pointer('move', 3000, 300);
      await pointer('up', 3000, 300);
      expect(transform()).toBe('translate(200px, 0px) scale(1.5)');

      Object.defineProperty(stage(), 'clientWidth', { value: 1100 });
      window.dispatchEvent(new Event('resize'));
      await settle();

      expect(transform()).toBe('translate(50px, 0px) scale(1.5)');
    });
  });

  describe('double tap', () => {
    it('enlarges the point touched, and the next one shows the whole photo', async () => {
      await tap(CENTER.x + 40, CENTER.y, 1000);
      expect(percent()).toBe('100%');
      await tap(CENTER.x + 42, CENTER.y, 1200);
      expect(percent()).toBe('250%');
      expect(transform()).toBe('translate(-63px, 0px) scale(2.5)');

      // O terceiro toque não é o segundo de um par novo.
      await tap(CENTER.x + 42, CENTER.y, 1300);
      expect(percent()).toBe('250%');
      await tap(CENTER.x + 42, CENTER.y, 1400);
      expect(percent()).toBe('100%');
    });

    it('is not two slow taps, nor two taps far from each other', async () => {
      await tap(300, 300, 1000);
      await tap(300, 300, 1400);
      expect(percent()).toBe('100%');

      await tap(400, 300, 1500);
      expect(percent()).toBe('100%');
    });

    it('is not the end of a drag', async () => {
      await tap(300, 300, 1000);
      await pointer('down', 300, 300, { at: 1100 });
      await pointer('move', 320, 300, { at: 1150 });
      await pointer('move', 300, 300, { at: 1180 });
      await pointer('up', 300, 300, { at: 1200 });

      expect(percent()).toBe('100%');
    });

    it('forgives a finger that trembles', async () => {
      await tap(300, 300, 1000);
      await pointer('down', 300, 300, { at: 1100 });
      await pointer('move', 304, 302, { at: 1150 });
      await pointer('up', 304, 302, { at: 1200 });

      expect(percent()).toBe('250%');
    });

    it('is not a touch the system took away', async () => {
      await tap(300, 300, 1000);
      await pointer('down', 300, 300, { at: 1100 });
      await pointer('cancel', 300, 300, { at: 1200 });

      expect(percent()).toBe('100%');
      expect(stage().classList.contains('cursor-grabbing')).toBe(false);
    });
  });

  describe('two fingers', () => {
    it('zooms by the distance between them, around the middle, and is no tap at the end', async () => {
      await pointer('down', CENTER.x - 50, CENTER.y);
      await pointer('down', CENTER.x + 50, CENTER.y, { id: 2 });
      await pointer('move', CENTER.x + 150, CENTER.y, { id: 2 });

      expect(percent()).toBe('200%');
      // O meio andou 50 px para a direita, e a foto foi junto.
      expect(transform()).toBe('translate(50px, 0px) scale(2)');

      await pointer('up', CENTER.x + 150, CENTER.y, { id: 2 });
      await pointer('up', CENTER.x - 50, CENTER.y);
      await tap(CENTER.x - 50, CENTER.y, 100);
      expect(percent()).toBe('200%');
    });

    it('goes on dragging with the finger that stayed', async () => {
      await pointer('down', CENTER.x - 50, CENTER.y);
      await pointer('down', CENTER.x + 50, CENTER.y, { id: 2 });
      await pointer('move', CENTER.x + 150, CENTER.y, { id: 2 });
      await pointer('up', CENTER.x + 150, CENTER.y, { id: 2 });
      await pointer('move', CENTER.x - 53, CENTER.y);

      expect(transform()).toBe('translate(47px, 0px) scale(2)');
    });

    it('ignores a third finger', async () => {
      await pointer('down', 300, 300);
      await pointer('down', 400, 300, { id: 2 });
      await pointer('down', 500, 300, { id: 3 });

      expect(captured).toEqual([1, 2]);
    });

    it('starts over with a new first finger, even if the end of the last gesture got lost', async () => {
      await click(button('Aumentar'));
      await pointer('down', 300, 300);
      await pointer('down', 400, 300, { id: 2 });

      await pointer('down', 300, 300);
      await pointer('move', 340, 300);

      expect(transform()).toBe('translate(40px, 0px) scale(1.5)');
    });
  });
});
