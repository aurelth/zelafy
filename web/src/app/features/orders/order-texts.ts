import { BRASILIA, CalendarDay, dayAndMonth, dayOf, sayDay } from '../../shared/util/calendar-day';
import { formatPostalCode } from '../../shared/util/postal-code';
import {
  DayPeriod,
  OrderAddress,
  OrderAnswer,
  OrderSchedule,
  OrderService,
  OrderTiming,
} from './order.models';

export const TIMINGS: readonly {
  readonly value: OrderTiming;
  readonly title: string;
  readonly description: string;
}[] = [
  {
    value: 'soon',
    title: 'O quanto antes',
    description: 'Os profissionais respondem assim que puderem',
  },
  { value: 'date', title: 'Escolher uma data', description: 'Você diz o dia e o período' },
  { value: 'flexible', title: 'Sou flexível', description: 'Aceito propostas para qualquer dia' },
];

export const PERIODS: readonly { readonly value: DayPeriod; readonly label: string }[] = [
  { value: 'morning', label: 'Manhã' },
  { value: 'afternoon', label: 'Tarde' },
  { value: 'any', label: 'Qualquer horário' },
];

/** "Elétrica · Chuveiro". */
export const serviceText = ({ category, service }: OrderService): string =>
  `${category} · ${service}`;

/** "Centro, Blumenau, SC": o que os profissionais veem antes do pagamento. */
export const placeText = (place: {
  readonly neighborhood: string;
  readonly city: string;
  readonly state: string;
}): string => `${place.neighborhood}, ${place.city}, ${place.state}`;

/** "Ter, 5 de janeiro · manhã". */
export function dayText(date: CalendarDay, period: DayPeriod | null): string {
  const part = PERIODS.find(({ value }) => value === period)?.label.toLocaleLowerCase('pt-BR');
  return part ? `${sayDay(date)} · ${part}` : sayDay(date);
}

/** "O quanto antes", "Sou flexível" ou "Ter, 5 de janeiro · qualquer horário". */
export function scheduleText({ timing, date, period }: OrderSchedule): string {
  return date === null
    ? (TIMINGS.find(({ value }) => value === timing)?.title ?? '')
    : dayText(date, period);
}

const time = new Intl.DateTimeFormat('pt-BR', {
  hour: 'numeric',
  minute: '2-digit',
  hourCycle: 'h23',
  timeZone: BRASILIA,
});

/** "16h20"; a hora cheia sai sem os minutos: "8h". */
export const hourText = (iso: string): string =>
  time.format(new Date(iso)).replace(':', 'h').replace(/h00$/, 'h');

/** "28 de dezembro, às 16h20". */
export const momentText = (iso: string): string =>
  `${dayAndMonth(dayOf(new Date(iso)))}, às ${hourText(iso)}`;

/** "seg, 4 de janeiro, às 8h", no meio da frase. */
export const deadlineText = (iso: string): string =>
  `${sayDay(dayOf(new Date(iso))).toLocaleLowerCase('pt-BR')}, às ${hourText(iso)}`;

/** O endereço inteiro, em duas linhas: só quem pediu e quem foi contratado o veem. */
export function addressText(address: OrderAddress): string {
  const street = [address.street, address.number, address.complement].filter(Boolean).join(', ');
  return `${street}\n${placeText(address)} · ${formatPostalCode(address.postalCode)}`;
}

/** Uma linha do pedido aberto: o nome do que é e o texto. */
export interface OrderRow {
  readonly name: string;
  readonly text: string;
}

/**
 * O pedido na ordem em que a pessoa o preencheu: as perguntas do serviço, o endereço (só quem pediu o vê), as perguntas de
 * todos, a descrição e quando.
 */
export function orderRows(
  order: {
    readonly answers: readonly OrderAnswer[];
    readonly description: string;
    readonly schedule: OrderSchedule;
  },
  where: OrderRow | null,
): readonly OrderRow[] {
  const answers = (common: boolean): readonly OrderRow[] =>
    order.answers
      .filter((answer) => answer.common === common)
      .map(({ question, values }) => ({ name: question, text: values.join(', ') }));
  return [
    ...answers(false),
    ...(where ? [where] : []),
    ...answers(true),
    { name: 'Descrição', text: order.description },
    { name: 'Quando', text: scheduleText(order.schedule) },
  ];
}
