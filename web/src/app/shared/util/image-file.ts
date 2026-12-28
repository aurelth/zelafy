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

/** Os arquivos escolhidos num `<input type="file">`, já limpo para a mesma foto poder ser escolhida de novo. */
export function takeFiles(event: Event): readonly File[] {
  const input = event.target as HTMLInputElement;
  const { files } = input;
  const chosen = Array.from({ length: files?.length ?? 0 }, (_, index) => files?.item(index));
  input.value = '';
  return chosen.filter((file) => file instanceof File);
}

/** O mesmo, para um campo de um arquivo só. */
export const takeFile = (event: Event): File | null => takeFiles(event).at(0) ?? null;
