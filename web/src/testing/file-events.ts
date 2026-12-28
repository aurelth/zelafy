// Os eventos de arquivo que o navegador dispara e o jsdom não sabe fazer: escolher um arquivo no campo e arrastar um
// arquivo para cima de uma zona. Servem aos testes das telas que recebem fotos.

/** O que o navegador põe no campo de arquivo: o jsdom não deixa escrever em `files`, então vai por propriedade. */
export function chooseFile(input: HTMLInputElement, file: File | null): void {
  chooseFiles(input, file ? [file] : []);
}

/** O mesmo, com vários arquivos de uma vez. */
export function chooseFiles(input: HTMLInputElement, files: readonly File[]): void {
  Object.defineProperty(input, 'files', {
    configurable: true,
    value: { length: files.length, item: (index: number) => files[index] ?? null },
  });
  input.dispatchEvent(new Event('change', { bubbles: true }));
}

/** Um evento de arrastar: o jsdom não tem DragEvent, então é um evento comum com o que a tela lê. */
export function dragEvent(
  zone: Element,
  type: 'dragenter' | 'dragover' | 'dragleave' | 'drop',
  extra: { files?: File[]; relatedTarget?: EventTarget | null } = {},
): Event {
  const event = new Event(type, { bubbles: true, cancelable: true });
  const files = extra.files ?? [];
  Object.defineProperty(event, 'dataTransfer', {
    value: { files: { length: files.length, item: (index: number) => files[index] ?? null } },
  });
  Object.defineProperty(event, 'relatedTarget', { value: extra.relatedTarget ?? null });
  zone.dispatchEvent(event);
  return event;
}

/** Uma foto de mentira. `bytes` muda só o tamanho que a tela lê, sem criar um arquivo de verdade desse tamanho. */
export function photoFile(name = 'eu.jpg', type = 'image/jpeg', bytes?: number): File {
  const file = new File(['abc'], name, { type });
  if (bytes !== undefined) {
    Object.defineProperty(file, 'size', { value: bytes });
  }
  return file;
}
