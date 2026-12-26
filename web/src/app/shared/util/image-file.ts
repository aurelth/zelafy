/** O que se aceita como foto em qualquer tela: o servidor confere de novo, pelos bytes. */
export const IMAGE_TYPES_ACCEPTED: readonly string[] = ['image/jpeg', 'image/png'];
export const IMAGE_MAX_BYTES = 10 * 1024 * 1024;

export type ImageFileProblem = 'type' | 'size';

/** Diz o que impede o arquivo de ser usado, ou nulo se ele serve. O tipo vem antes: um vídeo grande "não é foto". */
export function imageFileProblem(file: File): ImageFileProblem | null {
  if (!IMAGE_TYPES_ACCEPTED.includes(file.type)) {
    return 'type';
  }
  return file.size > IMAGE_MAX_BYTES ? 'size' : null;
}

/** O arquivo escolhido num `<input type="file">`, já limpo para a mesma foto poder ser escolhida de novo. */
export function takeFile(event: Event): File | null {
  const input = event.target as HTMLInputElement;
  const file = input.files?.item(0) ?? null;
  input.value = '';
  return file;
}
