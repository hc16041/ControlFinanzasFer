import { formatMoney } from './format'

export interface FixedCalendarItem {
  n: string
  a: number
  days?: number[]
  wk?: number[]
  g: string
}

export const CALENDAR_FIXED: FixedCalendarItem[] = [
  { n: 'Gasolina', a: 100, days: [9, 20, 25], g: 'Supervivencia' },
  { n: 'Comida', a: 50, wk: [2, 4], g: 'Supervivencia' },
  { n: 'Aporte Madre', a: 200, days: [15, 30], g: 'Familiar' },
  { n: 'Mantenimiento Vehículo', a: 50, days: [15], g: 'Transporte' },
  { n: 'Ahorro Empresarial', a: 50, days: [30], g: 'Negocio' },
  { n: 'Internet', a: 33, days: [24], g: 'Servicio' },
  { n: 'Luz', a: 35, days: [5], g: 'Servicio' },
  { n: 'Internet móvil', a: 13, days: [13], g: 'Servicio' },
  { n: 'Gimnasio', a: 30, days: [8], g: 'Servicio' },
  { n: 'Spotify', a: 4, days: [14], g: 'Servicio' },
  { n: 'opencode', a: 10, days: [25], g: 'Servicio' },
]

export interface CalendarDebt {
  n: string
  a: number
  d: number
  g: string
}

export const CALENDAR_DEBTS: CalendarDebt[] = [
  { n: 'Banco Agrícola', a: 240, d: 30, g: 'Prioridad baja' },
  { n: 'BAC Préstamo', a: 171, d: 3, g: 'Prioridad baja' },
  { n: 'BAC Extra', a: 153.3, d: 3, g: 'Prioridad media' },
  { n: 'Cuscatlán Extra 1', a: 57.67, d: 19, g: 'Prioridad alta' },
  { n: 'Cuscatlán Extra 2', a: 25.9, d: 19, g: 'Avalancha (atacar)' },
]

export interface CalendarCard {
  id?: string
  name: string
  cutoffDay: number | null
  dueDay: number | null
}

export type CalendarEventType = 'f' | 'd' | 'p' | 'c'

export interface CalendarEvent {
  d: number
  t: CalendarEventType
  n: string
  a: number | null
  s: string
}

export const EVENT_TYPE_LABELS: Record<CalendarEventType, string> = {
  f: 'Gasto fijo',
  d: 'Cuota de deuda',
  p: 'Pago tarjeta',
  c: 'Corte tarjeta',
}

export function daysInMonth(year: number, monthIndex: number): number {
  return new Date(year, monthIndex + 1, 0).getDate()
}

export function clampDay(year: number, monthIndex: number, day: number): number {
  return Math.min(day, daysInMonth(year, monthIndex))
}

export function buildEvents(year: number, monthIndex: number, cards: CalendarCard[]): CalendarEvent[] {
  const events: CalendarEvent[] = []
  const lastDay = daysInMonth(year, monthIndex)
  const add = (d: number, t: CalendarEventType, n: string, a: number | null, s: string) => {
    events.push({ d, t, n, a, s })
  }

  for (const item of CALENDAR_FIXED) {
    if (item.wk && item.wk.length > 0) {
      const matchingDays: number[] = []
      for (let day = 1; day <= lastDay; day++) {
        if (item.wk.includes(new Date(year, monthIndex, day).getDay())) {
          matchingDays.push(day)
        }
      }
      for (const day of matchingDays) {
        const weekdayName = new Date(year, monthIndex, day).getDay() === 2 ? 'martes' : 'jueves'
        add(day, 'f', item.n, item.a / matchingDays.length, `${item.g} · ${weekdayName}`)
      }
    } else if (item.days && item.days.length > 0) {
      const clampedDays = [...new Set(item.days.map((day) => clampDay(year, monthIndex, day)))]
      for (const day of clampedDays) {
        const suffix = clampedDays.length > 1 ? ` · parte de ${formatMoney(item.a)}` : ''
        add(day, 'f', item.n, item.a / clampedDays.length, `${item.g}${suffix}`)
      }
    }
  }

  for (const debt of CALENDAR_DEBTS) {
    add(clampDay(year, monthIndex, debt.d), 'd', debt.n, debt.a, debt.g)
  }

  for (const card of cards) {
    if (card.cutoffDay) {
      add(clampDay(year, monthIndex, card.cutoffDay), 'c', `Corte ${card.name}`, null, 'Fecha de corte')
    }
    if (card.dueDay) {
      add(clampDay(year, monthIndex, card.dueDay), 'p', `Pago ${card.name}`, null, 'Fecha límite de pago')
    }
  }

  const order: Record<CalendarEventType, number> = { d: 0, p: 1, f: 2, c: 3 }
  return events.sort((left, right) => left.d - right.d || order[left.t] - order[right.t])
}

export function roundMoney(value: number): number {
  return Math.round(value * 100) / 100
}

export function fixedMonthlyTotal(): number {
  return roundMoney(CALENDAR_FIXED.reduce((total, item) => total + item.a, 0))
}

export function debtMonthlyTotal(): number {
  return roundMoney(CALENDAR_DEBTS.reduce((total, item) => total + item.a, 0))
}

export function monthlyCommitment(): number {
  return roundMoney(fixedMonthlyTotal() + debtMonthlyTotal())
}

export function sumEventAmounts(events: CalendarEvent[]): number {
  return roundMoney(events.reduce((total, event) => total + (event.a ?? 0), 0))
}
