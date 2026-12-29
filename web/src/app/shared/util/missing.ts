/** O resumo do que falta num formulário, em cima do botão; nulo se não falta nada. */
export function missingText(count: number): string | null {
  if (count === 0) {
    return null;
  }
  return count === 1
    ? 'Falta 1 item. Veja o que está em vermelho.'
    : `Faltam ${count} itens. Veja o que está em vermelho.`;
}
