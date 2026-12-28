import { BRASILIA, dayOf } from './calendar-day';

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
/** A partir de quantos dias "há N dias" dá lugar à data inteira ("em 15/11/2026"). */
const AGO_LIMIT_DAYS = 30;

const dateFormat = new Intl.DateTimeFormat('pt-BR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: BRASILIA,
});

/** "15/12/2026". */
export function formatDate(iso: string): string {
  return dateFormat.format(new Date(iso));
}

/** Quantos dias do calendário de Brasília separam as duas datas (ontem às 23h e hoje às 8h: 1 dia). */
function calendarDaysBetween(earlier: Date, later: Date): number {
  const [y1, m1, d1] = dayOf(earlier).split('-').map(Number);
  const [y2, m2, d2] = dayOf(later).split('-').map(Number);
  return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / DAY);
}

/**
 * Quanto tempo faz, em português: "agora mesmo", "há 12 min", "há 5 h" (até 24 h corridas), depois pelos dias do
 * calendário de Brasília: "ontem", "há 3 dias" e, a partir de 30 dias, a data ("em 15/11/2026"). Hora no futuro
 * (relógio do computador atrasado) vale como "agora mesmo".
 */
export function timeAgo(iso: string, now: Date): string {
  const elapsed = now.getTime() - new Date(iso).getTime();
  if (elapsed < MINUTE) {
    return 'agora mesmo';
  }
  if (elapsed < HOUR) {
    return `há ${Math.floor(elapsed / MINUTE)} min`;
  }
  if (elapsed < DAY) {
    return `há ${Math.floor(elapsed / HOUR)} h`;
  }
  const days = calendarDaysBetween(new Date(iso), now);
  if (days === 1) {
    return 'ontem';
  }
  return days < AGO_LIMIT_DAYS ? `há ${days} dias` : `em ${formatDate(iso)}`;
}
