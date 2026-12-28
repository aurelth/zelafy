import { QUESTION_KINDS, QuestionDraft, hasOptions } from './admin-catalog.models';

/** "3 serviços", "1 serviço", "sem serviços". */
export const counted = (total: number, one: string, many: string): string =>
  total === 0 ? `sem ${many}` : `${total} ${total === 1 ? one : many}`;

/** "3 pessoas na lista de espera", "ninguém na lista de espera". */
export const waitingText = (waiting: number): string =>
  waiting === 0
    ? 'ninguém na lista de espera'
    : `${waiting} ${waiting === 1 ? 'pessoa' : 'pessoas'} na lista de espera`;

/** A linha de apoio de uma pergunta: "Uma escolha, obrigatória: Sim, Não". */
export function questionSummary(question: QuestionDraft): string {
  const kind = QUESTION_KINDS.find((item) => item.kind === question.kind)?.name ?? question.kind;
  const required = question.required ? 'obrigatória' : 'opcional';
  const options = hasOptions(question.kind) ? `: ${question.options.join(', ')}` : '';
  return `${kind}, ${required}${options}`;
}

/** As perguntas que todo pedido faz sempre: o pedido depende delas, então não se tira nem se muda. */
export const FIXED_FIRST = { text: 'Onde vai ser?', summary: 'CEP, número e complemento' } as const;

export const FIXED_LAST: readonly { readonly text: string; readonly summary: string }[] = [
  { text: 'Descreva o que você precisa', summary: 'Texto de até 500 letras' },
  { text: 'Fotos', summary: 'Opcional, até 5 fotos' },
  { text: 'Quando?', summary: 'O quanto antes, uma data ou flexível' },
];
