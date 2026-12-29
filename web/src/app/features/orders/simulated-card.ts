/**
 * O cartão no pagamento de mentira. No de verdade, quem processa o pagamento troca o número por um código dentro do
 * navegador; aqui a troca é esta, e o número também não sai da tela. Um número que termina em 0000 é recusado, para dar
 * para testar a recusa.
 */
export const simulatedCardToken = (number: string): string =>
  number.replace(/\D/g, '').endsWith('0000') ? 'simulated-declined' : 'simulated-approved';
