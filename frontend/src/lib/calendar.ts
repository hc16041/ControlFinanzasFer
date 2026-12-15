import type { CalendarEventType } from '../api/client'
import { isoFromDate } from './format'

export const CALENDAR_TYPES: CalendarEventType[] = ['expense', 'debt', 'cardPayment', 'cardCutoff']

export const CALENDAR_TYPE_LABELS: Record<CalendarEventType, string> = {
  expense: 'Gasto fijo',
  debt: 'Cuota de deuda',
  cardPayment: 'Pago tarjeta',
  cardCutoff: 'Corte tarjeta',
}

export const CALENDAR_TYPE_CLASS: Record<CalendarEventType, string> = {
  expense: 'f',
  debt: 'd',
  cardPayment: 'p',
  cardCutoff: 'c',
}

export const CALENDAR_TYPE_ORDER: Record<CalendarEventType, number> = {
  debt: 0,
  cardPayment: 1,
  expense: 2,
  cardCutoff: 3,
}

export const WEEKDAY_NAMES_BY_ISO: Record<number, string> = {
  1: 'lunes',
  2: 'martes',
  3: 'miércoles',
  4: 'jueves',
  5: 'viernes',
  6: 'sábado',
  7: 'domingo',
}

export function calendarRange(today: Date, monthCount = 13): { from: string; to: string } {
  const start = new Date(today.getFullYear(), today.getMonth(), 1)
  const end = new Date(today.getFullYear(), today.getMonth() + monthCount, 0)
  return { from: isoFromDate(start), to: isoFromDate(end) }
}

export function weekdaysLabel(weekdays: number[]): string {
  return weekdays
    .slice()
    .sort((left, right) => left - right)
    .map((day) => WEEKDAY_NAMES_BY_ISO[day] ?? String(day))
    .join(', ')
}

export function ruleScheduleLabel(rule: {
  days: number[]
  weekdays: number[]
  dayAmounts?: { day: number }[]
}): string {
  if (rule.days.length > 0) {
    const days = `Días ${rule.days.slice().sort((left, right) => left - right).join(', ')}`
    return rule.dayAmounts && rule.dayAmounts.length > 0 ? `${days} · montos por día` : days
  }
  if (rule.weekdays.length > 0) {
    const label = weekdaysLabel(rule.weekdays)
    return label.charAt(0).toUpperCase() + label.slice(1)
  }
  return 'Sin horario'
}
