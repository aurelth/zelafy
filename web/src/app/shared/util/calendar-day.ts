/** Todo dia e toda hora que o Zelafy mostra são os de Brasília, em qualquer computador. */
export const BRASILIA = 'America/Sao_Paulo';

/** Um dia do calendário, "2026-12-28". A ordem das letras é a ordem dos dias, então `<` e `>` valem. */
export type CalendarDay = string;

/** O formato en-CA já vem ano-mês-dia. */
const dayKey = new Intl.DateTimeFormat('en-CA', {
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  timeZone: BRASILIA,
});
const weekdayShort = new Intl.DateTimeFormat('pt-BR', { weekday: 'short', timeZone: 'UTC' });
const weekdayLong = new Intl.DateTimeFormat('pt-BR', { weekday: 'long', timeZone: 'UTC' });
const monthLong = new Intl.DateTimeFormat('pt-BR', { month: 'long', timeZone: 'UTC' });

const pad = (value: number): string => String(value).padStart(2, '0');
const keyOf = (date: Date): CalendarDay => date.toISOString().slice(0, 10);
/** O dia ao meio-dia UTC: serve só para contas de calendário, sem fuso no meio. */
const noon = (day: CalendarDay): Date => new Date(`${day}T12:00:00Z`);
const capital = (text: string): string => text.charAt(0).toLocaleUpperCase('pt-BR') + text.slice(1);

/** O dia em Brasília naquele instante. */
export const dayOf = (instant: Date): CalendarDay => dayKey.format(instant);

export function addDays(day: CalendarDay, days: number): CalendarDay {
  const date = noon(day);
  date.setUTCDate(date.getUTCDate() + days);
  return keyOf(date);
}

/** O primeiro dia do mês que fica `months` meses depois do mês deste dia. */
export function firstOfMonth(day: CalendarDay, months = 0): CalendarDay {
  const date = noon(day);
  return keyOf(new Date(Date.UTC(date.getUTCFullYear(), date.getUTCMonth() + months, 1, 12)));
}

/** O mesmo dia do mês vizinho; se ele não existe (31 de fevereiro), o último dia daquele mês. */
export function addMonths(day: CalendarDay, months: number): CalendarDay {
  const first = firstOfMonth(day, months);
  const last = addDays(firstOfMonth(first, 1), -1);
  const wanted = `${first.slice(0, 8)}${pad(noon(day).getUTCDate())}`;
  return wanted < last ? wanted : last;
}

/** As semanas do mês deste dia, de domingo a sábado; nulo onde o dia é de outro mês. */
export function weeksOfMonth(day: CalendarDay): readonly (readonly (CalendarDay | null)[])[] {
  const first = firstOfMonth(day);
  const blanks = noon(first).getUTCDay();
  const size = noon(addDays(firstOfMonth(first, 1), -1)).getUTCDate();
  return Array.from({ length: Math.ceil((blanks + size) / 7) }, (_, week) =>
    Array.from({ length: 7 }, (__, weekday) => {
      const index = week * 7 + weekday - blanks;
      return index < 0 || index >= size ? null : addDays(first, index);
    }),
  );
}

export const dayNumber = (day: CalendarDay): number => noon(day).getUTCDate();

/** "5 de janeiro", "1º de janeiro". */
export function dayAndMonth(day: CalendarDay): string {
  const date = noon(day);
  const number = date.getUTCDate();
  return `${number === 1 ? '1º' : number} de ${monthLong.format(date)}`;
}

/** "Ter, 5 de janeiro". */
export const sayDay = (day: CalendarDay): string =>
  `${capital(weekdayShort.format(noon(day)).slice(0, 3))}, ${dayAndMonth(day)}`;

/** "segunda, 28 de dezembro". */
export const sayDayInFull = (day: CalendarDay): string =>
  `${weekdayLong.format(noon(day)).split('-')[0]}, ${dayAndMonth(day)}`;

/** "Janeiro de 2027". */
export const sayMonth = (day: CalendarDay): string => {
  const date = noon(day);
  return `${capital(monthLong.format(date))} de ${date.getUTCFullYear()}`;
};
