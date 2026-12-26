/**
 * A conta do zoom de uma foto, sem tela: quanto está ampliada e quanto foi arrastada. As distâncias são em pixels,
 * medidas a partir do centro do espaço da foto; 1 (100%) é a foto inteira, ajustada a esse espaço.
 */
export interface ZoomView {
  readonly zoom: number;
  readonly x: number;
  readonly y: number;
}

export interface Point {
  readonly x: number;
  readonly y: number;
}

export interface Size {
  readonly width: number;
  readonly height: number;
}

/** A foto inteira na tela. */
export const FIT: ZoomView = { zoom: 1, x: 0, y: 0 };
export const MAX_ZOOM = 4;
/** Quanto cada toque em "+" ou "−" muda. */
export const ZOOM_STEP = 0.5;
/** Aonde leva o toque duplo numa foto inteira. */
export const TAP_ZOOM = 2.5;

const CENTER: Point = { x: 0, y: 0 };

const clamp = (value: number, min: number, max: number): number =>
  Math.min(max, Math.max(min, value));

/** Muda o zoom deixando parado o ponto `at` (onde está o mouse ou o meio dos dois dedos). */
export function zoomTo(view: ZoomView, zoom: number, at: Point = CENTER): ZoomView {
  const next = clamp(zoom, 1, MAX_ZOOM);
  if (next === 1) {
    return FIT;
  }
  const ratio = next / view.zoom;
  return { zoom: next, x: at.x - (at.x - view.x) * ratio, y: at.y - (at.y - view.y) * ratio };
}

/** O degrau seguinte de "+" (1) ou "−" (-1): de 137% vai a 150% ou a 100%, sempre um múltiplo do passo. */
export function zoomStep(zoom: number, direction: 1 | -1): number {
  const steps = Number((zoom / ZOOM_STEP).toFixed(3));
  const next = direction === 1 ? Math.floor(steps) + 1 : Math.ceil(steps) - 1;
  return clamp(next * ZOOM_STEP, 1, MAX_ZOOM);
}

/** Quanto a roda do mouse (ou os dois dedos no touchpad, que chegam com `pinch`) muda o zoom. */
export function wheelZoom(zoom: number, deltaY: number, pinch: boolean): number {
  return zoom * Math.exp(-deltaY * (pinch ? 0.01 : 0.002));
}

/** O tamanho da foto inteira (100%) dentro do espaço dela, sem cortar nem esticar. */
export function fitted(photo: Size, box: Size): Size {
  if (photo.width <= 0 || photo.height <= 0) {
    return { width: 0, height: 0 };
  }
  const scale = Math.min(box.width / photo.width, box.height / photo.height);
  return { width: photo.width * scale, height: photo.height * scale };
}

/** Segura a foto dentro do espaço: só dá para arrastar até a borda dela, e o que cabe inteiro fica no centro. */
export function hold(view: ZoomView, photo: Size, stage: Size): ZoomView {
  const limitX = Math.max(0, (photo.width * view.zoom - stage.width) / 2);
  const limitY = Math.max(0, (photo.height * view.zoom - stage.height) / 2);
  return {
    zoom: view.zoom,
    x: clamp(view.x, -limitX, limitX),
    y: clamp(view.y, -limitY, limitY),
  };
}
