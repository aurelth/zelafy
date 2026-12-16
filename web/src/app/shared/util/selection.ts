/**
 * Marca ou desmarca `value` na escolha atual e devolve a lista na ordem das opções (a ordem em que a tela as
 * mostra), sem repetir nem guardar o que não é opção: assim o que vai para a API é sempre o mesmo para a
 * mesma escolha, e um código antigo que sobrou de uma resposta do servidor não fica preso na lista.
 */
export function toggled(
  options: readonly string[],
  current: readonly string[],
  value: string,
): readonly string[] {
  const chosen = new Set(current);
  if (chosen.has(value)) {
    chosen.delete(value);
  } else {
    chosen.add(value);
  }
  return options.filter((option) => chosen.has(option));
}

/** Só os códigos que são opção, na ordem das opções (o que vem de fora entra assim na tela). */
export const onlyOptions = (options: readonly string[], values: readonly string[]): string[] =>
  options.filter((option) => values.includes(option));
