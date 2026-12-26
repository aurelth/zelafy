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

/** Até onde o zoom de uma janela vai e quanto cada toque em "+" ou "−" muda. */
export interface ZoomRange {
  readonly max: number;
  readonly step: number;
}

const CENTER: Point = { x: 0, y: 0 };

const clamp = (value: number, min: number, max: number): number =>
  Math.min(max, Math.max(min, value));

/** Muda o zoom, de 1 a `max`, deixando parado o ponto `at` (onde está o mouse ou o meio dos dois dedos). */
export function zoomTo(view: ZoomView, zoom: number, max: number, at: Point = CENTER): ZoomView {
  const next = clamp(zoom, 1, max);
  const ratio = next / view.zoom;
  return { zoom: next, x: at.x - (at.x - view.x) * ratio, y: at.y - (at.y - view.y) * ratio };
}

/** O degrau seguinte de "+" (1) ou "−" (-1): de 137% vai a 150% ou a 100%, sempre um múltiplo do passo. */
export function zoomStep(zoom: number, direction: 1 | -1, { max, step }: ZoomRange): number {
  const steps = Number((zoom / step).toFixed(3));
  const next = direction === 1 ? Math.floor(steps) + 1 : Math.ceil(steps) - 1;
  return clamp(next * step, 1, max);
}

/** Quanto a roda do mouse (ou os dois dedos no touchpad, que chegam com `pinch`) muda o zoom. */
export function wheelZoom(zoom: number, deltaY: number, pinch: boolean): number {
  return zoom * Math.exp(-deltaY * (pinch ? 0.01 : 0.002));
}

/** O tamanho da foto inteira (100%) dentro do espaço dela, sem cortar nem esticar. */
export function fitted(photo: Size, box: Size): Size {
  return scaled(photo, Math.min(box.width / photo.width, box.height / photo.height));
}

/** O tamanho da foto que cobre o espaço inteiro (100% no recorte), sem esticar: o que sobra fica de fora. */
export function covering(photo: Size, box: Size): Size {
  return scaled(photo, Math.max(box.width / photo.width, box.height / photo.height));
}

function scaled(photo: Size, scale: number): Size {
  return photo.width > 0 && photo.height > 0
    ? { width: photo.width * scale, height: photo.height * scale }
    : { width: 0, height: 0 };
}

export interface Crop {
  readonly x: number;
  readonly y: number;
  readonly side: number;
}

/** O quadrado da foto original que aparece num espaço quadrado de `box` pixels (`covering` é o tamanho em 100%). */
export function cropOf(view: ZoomView, photo: Size, box: number): Crop {
  const scale = (covering(photo, { width: box, height: box }).width / photo.width) * view.zoom;
  const side = box / scale;
  return {
    x: photo.width / 2 - view.x / scale - side / 2,
    y: photo.height / 2 - view.y / scale - side / 2,
    side,
  };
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
