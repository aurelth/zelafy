/** As palavras do nome, sem espaços sobrando. Sem nome, nenhuma. */
const words = (name: string | null | undefined): string[] =>
  (name ?? '').split(/\s+/).filter((word) => word.length > 0);

/** O primeiro nome ("Marina Souza" vira "Marina"), ou nulo quando não há nome. */
export function firstName(name: string | null | undefined): string | null {
  return words(name)[0] ?? null;
}

/**
 * As iniciais do avatar: a primeira letra do primeiro nome e a do último ("Marina Souza" vira "MS").
 * Quem tem uma palavra só fica com uma letra. Sem nome, vazio: o avatar mostra o ícone de pessoa.
 * `Array.from` separa por letra inteira, para um emoji ou uma letra fora do básico não virar lixo.
 */
export function initials(name: string | null | undefined): string {
  const parts = words(name);
  if (parts.length === 0) {
    return '';
  }
  const letter = (word: string): string => Array.from(word)[0] ?? '';
  const last = parts.length > 1 ? letter(parts[parts.length - 1]) : '';
  return (letter(parts[0]) + last).toLocaleUpperCase('pt-BR');
}
