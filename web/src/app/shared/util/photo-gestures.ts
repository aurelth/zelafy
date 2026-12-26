import { signal } from '@angular/core';
import { Point, ZoomView, wheelZoom, zoomTo } from './zoom-view';

/** Até quantos pixels o dedo pode andar e ainda ser um toque, e não um arrasto. */
const TAP_SLOP = 8;

const ARROWS: Readonly<Record<string, Point>> = {
  ArrowLeft: { x: 1, y: 0 },
  ArrowRight: { x: -1, y: 0 },
  ArrowUp: { x: 0, y: 1 },
  ArrowDown: { x: 0, y: -1 },
};

export const distance = (a: Point, b: Point): number => Math.hypot(a.x - b.x, a.y - b.y);

/** O ponto do toque medido a partir do centro do espaço da foto, como a conta do zoom espera. */
export function fromCenter(event: MouseEvent): Point {
  return centered({ x: event.clientX, y: event.clientY }, event.currentTarget as HTMLElement);
}

function centered(point: Point, stage: HTMLElement): Point {
  const box = stage.getBoundingClientRect();
  return { x: point.x - box.left - box.width / 2, y: point.y - box.top - box.height / 2 };
}

/** O que os gestos precisam da janela: a foto como está agora, como mostrá-la de outro jeito e até onde o zoom vai. */
export interface GestureStage {
  readonly view: () => ZoomView;
  /** Mostra a foto assim, já segurando-a dentro do espaço. */
  readonly show: (view: ZoomView) => void;
  readonly maxZoom: number;
}

/**
 * Mexer numa foto com o mouse ou os dedos: arrastar, dois dedos para o zoom e a roda. É o mesmo na janela "Ampliar" dos
 * documentos e no recorte da foto de perfil; cada uma diz o que é a foto dela e onde ela para.
 */
export class PhotoGestures {
  private readonly holding = signal(false);
  /** Há um dedo (ou o mouse) segurando a foto. */
  readonly dragging = this.holding.asReadonly();

  // O gesto em andamento: os dedos encostados e se já andaram.
  private readonly fingers = new Map<number, Point>();
  private pressedAt: Point = { x: 0, y: 0 };
  private moved = false;

  constructor(private readonly stage: GestureStage) {}

  down(event: PointerEvent): void {
    if (event.isPrimary) {
      // O primeiro dedo começa um gesto novo, mesmo que o fim do anterior tenha se perdido.
      this.fingers.clear();
    }
    if (event.button !== 0 || this.fingers.size === 2) {
      return;
    }
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    this.moved = this.fingers.size > 0;
    this.pressedAt = { x: event.clientX, y: event.clientY };
    this.fingers.set(event.pointerId, this.pressedAt);
    this.holding.set(true);
  }

  move(event: PointerEvent): void {
    const before = this.fingers.get(event.pointerId);
    if (before === undefined) {
      return;
    }
    const now = { x: event.clientX, y: event.clientY };
    this.fingers.set(event.pointerId, now);
    const other = [...this.fingers].find(([id]) => id !== event.pointerId)?.[1];
    if (other !== undefined) {
      this.pinch(before, now, other, event.currentTarget as HTMLElement);
      return;
    }
    this.moved ||= distance(this.pressedAt, now) > TAP_SLOP;
    if (this.moved) {
      this.pan({ x: now.x - before.x, y: now.y - before.y });
    }
  }

  /** O dedo saiu (ou o gesto foi interrompido); diz se foi só um toque, sem arrastar. */
  up(event: PointerEvent): boolean {
    const known = this.fingers.delete(event.pointerId);
    if (this.fingers.size > 0) {
      return false;
    }
    this.holding.set(false);
    return known && !this.moved;
  }

  wheel(event: WheelEvent): void {
    event.preventDefault();
    // Alguns navegadores contam a roda em linhas, e não em pixels.
    const delta = event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY * 16 : event.deltaY;
    const { zoom } = this.stage.view();
    this.zoom(wheelZoom(zoom, delta, event.ctrlKey), fromCenter(event));
  }

  /** As setas do teclado andam `by` pixels na foto; diz se a tecla era uma delas. */
  arrow(key: string, by: number): boolean {
    const direction = Object.hasOwn(ARROWS, key) ? ARROWS[key] : undefined;
    if (direction === undefined) {
      return false;
    }
    this.pan({ x: direction.x * by, y: direction.y * by });
    return true;
  }

  /** Muda o zoom, deixando parado o ponto `at` (o centro, se nada for dito). */
  zoom(zoom: number, at?: Point): void {
    this.stage.show(zoomTo(this.stage.view(), zoom, this.stage.maxZoom, at));
  }

  private pan(by: Point): void {
    const view = this.stage.view();
    this.stage.show({ ...view, x: view.x + by.x, y: view.y + by.y });
  }

  /** Um dos dois dedos andou: o zoom segue a distância entre eles, e a foto segue o ponto do meio. */
  private pinch(before: Point, now: Point, other: Point, stage: HTMLElement): void {
    const ratio = distance(now, other) / Math.max(1, distance(before, other));
    const middle = centered({ x: (before.x + other.x) / 2, y: (before.y + other.y) / 2 }, stage);
    const { zoom } = this.stage.view();
    const view = zoomTo(this.stage.view(), zoom * ratio, this.stage.maxZoom, middle);
    this.stage.show({
      ...view,
      x: view.x + (now.x - before.x) / 2,
      y: view.y + (now.y - before.y) / 2,
    });
  }
}
