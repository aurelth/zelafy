import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { textOf } from '../../../testing/auth-store-fake';
import { allowPointerCapture, firePointer } from '../../../testing/pointer';
import { Crop } from '../../shared/util/zoom-view';
import { PhotoCrop } from './photo-crop';
import { OpenedPhoto } from '../../shared/util/photo-files';

/** Uma foto em pé de 1400 x 2800: em 100%, a largura toda cabe no círculo de 280, e cada ponto da tela são 5 da foto. */
const PHOTO: OpenedPhoto = {
  url: 'blob:1',
  image: document.createElement('canvas'),
  size: { width: 1400, height: 2800 },
};

@Component({
  imports: [PhotoCrop],
  template: `
    @if (open()) {
      <zf-photo-crop [photo]="photo" (saved)="saved.push($event)" (closed)="open.set(false)" />
    }
  `,
})
class Host {
  readonly open = signal(true);
  readonly photo = PHOTO;
  readonly saved: Crop[] = [];
}

describe('PhotoCrop', () => {
  let fixture: ReturnType<typeof TestBed.createComponent<Host>>;
  let host: Host;
  let undo: () => void;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const el = (selector: string): HTMLElement => root().querySelector<HTMLElement>(selector)!;
  const button = (name: string): HTMLButtonElement =>
    [...root().querySelectorAll('button')].find(
      (b) => (b.getAttribute('aria-label') ?? textOf(b)) === name,
    )!;
  const range = (): HTMLInputElement => el('input[type="range"]') as HTMLInputElement;
  const stage = (): HTMLElement => el('[data-stage]');
  const settle = (): Promise<void> => fixture.whenStable();
  const click = async (name: string): Promise<void> => {
    button(name).click();
    await settle();
  };
  const slide = async (percent: number): Promise<void> => {
    range().value = String(percent);
    range().dispatchEvent(new Event('input'));
    await settle();
  };
  const key = async (name: string): Promise<KeyboardEvent> => {
    const event = new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true });
    stage().dispatchEvent(event);
    await settle();
    return event;
  };
  const drag = async (x: number, y: number): Promise<void> => {
    firePointer(stage(), 'down', 0, 0);
    firePointer(stage(), 'move', x, y);
    firePointer(stage(), 'up', x, y);
    await settle();
  };
  /** O que "Salvar foto" manda agora. */
  const crop = async (): Promise<Crop> => {
    await click('Salvar foto');
    return host.saved.at(-1)!;
  };

  beforeEach(async () => {
    undo = allowPointerCapture().undo;
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    document.body.appendChild(root());
    await settle();
    stage().getBoundingClientRect = () => ({ left: 0, top: 0, width: 400, height: 300 }) as DOMRect;
  });

  afterEach(() => {
    root().remove();
    document.body.style.overflow = '';
    undo();
  });

  it('is a dialog named "Ajuste a foto", with the photo covering the circle', () => {
    const dialog = el('[role="dialog"]');
    expect(textOf(el(`#${dialog.getAttribute('aria-labelledby')!}`))).toBe('Ajuste a foto');
    expect(textOf(dialog)).toContain('Arraste para posicionar o rosto no círculo.');
    const image = el('img') as HTMLImageElement;
    expect(image.src).toBe('blob:1');
    expect(image.style.width).toBe('280px');
    expect(image.style.height).toBe('560px');
    // A parte transparente de um PNG é salva em branco: aqui ela já aparece assim.
    expect(image.className).toContain('bg-white');
  });

  it('opens at 125% with the photo a bit lower, and saves exactly what is in the circle', async () => {
    expect(range().value).toBe('125');
    expect(range().getAttribute('aria-valuetext')).toBe('125%');

    const { x, y, side } = await crop();

    // 280 px na tela a 125% são 1120 da foto; 24 px para baixo mostram 96 pontos mais para cima.
    expect(side).toBeCloseTo(1120);
    expect(x).toBeCloseTo(140);
    expect(y).toBeCloseTo(840 - 96);
  });

  it('follows the bar and the buttons, from 100% to 300%', async () => {
    await slide(200);
    expect((await crop()).side).toBeCloseTo(700);
    await click('Aumentar');
    expect(range().value).toBe('225');
    await click('Diminuir');
    await click('Diminuir');
    expect(range().value).toBe('175');

    await slide(300);
    await click('Aumentar');
    expect(range().value).toBe('300');
    // A barra não passa de 300 sozinha: quem prova o limite é a foto que sai.
    expect((await crop()).side).toBeCloseTo(1400 / 3);
    await slide(100);
    await click('Diminuir');
    expect(range().value).toBe('100');
    expect((await crop()).side).toBeCloseTo(1400);
  });

  it('follows the drag, and never leaves an empty piece in the circle', async () => {
    await slide(200);
    const before = await crop();

    await drag(-30, 40);
    const after = await crop();
    expect(after.x - before.x).toBeCloseTo(75);
    expect(after.y - before.y).toBeCloseTo(-100);

    await drag(9999, 9999);
    const corner = await crop();
    expect(corner.x).toBeCloseTo(0);
    expect(corner.y).toBeCloseTo(0);

    await drag(-9999, -9999);
    const other = await crop();
    expect(other.x + other.side).toBeCloseTo(1400);
    expect(other.y + other.side).toBeCloseTo(2800);
  });

  it('comes back from the edge as soon as the drag turns around', async () => {
    await drag(9999, 9999);
    const edge = await crop();

    await drag(-28, 0);

    expect((await crop()).x - edge.x).toBeCloseTo(112);
  });

  it('shows the hand closed only while the photo is held', async () => {
    expect(stage().className).toContain('cursor-grab');
    firePointer(stage(), 'down', 0, 0);
    await settle();
    expect(stage().className).toContain('cursor-grabbing');
    firePointer(stage(), 'cancel', 0, 0);
    await settle();
    expect(stage().className).not.toContain('cursor-grabbing');
  });

  it('zooms with the wheel, without scrolling the page', async () => {
    const event = new WheelEvent('wheel', { deltaY: -200, bubbles: true, cancelable: true });
    stage().dispatchEvent(event);
    await settle();

    expect(event.defaultPrevented).toBe(true);
    expect(Number(range().value)).toBeGreaterThan(125);
  });

  it('moves with the arrow keys and leaves the other keys alone', async () => {
    await slide(200);
    const before = await crop();

    expect((await key('ArrowLeft')).defaultPrevented).toBe(true);
    await key('ArrowUp');
    const after = await crop();
    expect(before.x - after.x).toBeCloseTo(25);
    expect(before.y - after.y).toBeCloseTo(25);

    expect((await key('a')).defaultPrevented).toBe(false);
    expect((await key('toString')).defaultPrevented).toBe(false);
    expect(await crop()).toEqual(after);
  });

  it.each(['Fechar', 'Cancelar'])('closes with "%s" without saving', async (name) => {
    await click(name);

    expect(host.open()).toBe(false);
    expect(host.saved).toEqual([]);
  });

  it('closes with Escape', async () => {
    await key('Escape');

    expect(host.open()).toBe(false);
  });
});
