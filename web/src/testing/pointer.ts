// O jsdom não tem PointerEvent nem captura de ponteiro: o mouse e os dedos dos testes de foto são feitos aqui.

export interface PointerInit {
  readonly id?: number;
  readonly at?: number;
  readonly button?: number;
}

/** Um dedo (ou o mouse) encostando, andando, saindo ou sendo interrompido em cima de `stage`. */
export function firePointer(
  stage: Element,
  type: 'down' | 'move' | 'up' | 'cancel',
  x: number,
  y: number,
  { id = 1, at = 0, button = 0 }: PointerInit = {},
): void {
  const event = new MouseEvent(`pointer${type}`, { bubbles: true, clientX: x, clientY: y, button });
  Object.defineProperties(event, {
    pointerId: { value: id },
    isPrimary: { value: id === 1 },
    timeStamp: { value: at },
  });
  stage.dispatchEvent(event);
}

/** Aceita a captura do ponteiro; devolve quem foi capturado e como desfazer. */
export function allowPointerCapture(): { captured: number[]; undo: () => void } {
  const captured: number[] = [];
  HTMLElement.prototype.setPointerCapture = (id) => captured.push(id);
  return {
    captured,
    undo: () => {
      Reflect.deleteProperty(HTMLElement.prototype, 'setPointerCapture');
    },
  };
}
