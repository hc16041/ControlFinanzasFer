export const MONTH_NAMES = [
  'enero',
  'febrero',
  'marzo',
  'abril',
  'mayo',
  'junio',
  'julio',
  'agosto',
  'septiembre',
  'octubre',
  'noviembre',
  'diciembre',
]

export const MONTH_SHORT = [
  'ene',
  'feb',
  'mar',
  'abr',
  'may',
  'jun',
  'jul',
  'ago',
  'sep',
  'oct',
  'nov',
  'dic',
]

export const WEEKDAY_SHORT = ['dom', 'lun', 'mar', 'mié', 'jue', 'vie', 'sáb']

export function formatMoney(value: number, options?: { signed?: boolean }): string {
  const normalized = Math.round(value * 100) / 100
  const absolute = Math.abs(normalized)
  const text = `${absolute.toLocaleString('es-ES', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })} US$`
  if (options?.signed) {
    if (normalized > 0) return `+${text}`
    if (normalized < 0) return `-${text}`
    return text
  }
  return normalized < 0 ? `-${text}` : text
}

function pad2(value: number): string {
  return String(value).padStart(2, '0')
}

export function isoFromDate(date: Date): string {
  return `${date.getFullYear()}-${pad2(date.getMonth() + 1)}-${pad2(date.getDate())}`
}

export function todayIso(): string {
  return isoFromDate(new Date())
}

export function monthKey(date: Date = new Date()): string {
  return `${date.getFullYear()}-${pad2(date.getMonth() + 1)}`
}

export function parseMonth(month: string): { year: number; monthIndex: number } {
  const [yearText, monthText] = month.split('-')
  const year = Number(yearText)
  const monthIndex = Number(monthText) - 1
  if (!Number.isInteger(year) || !Number.isInteger(monthIndex) || monthIndex < 0 || monthIndex > 11) {
    const now = new Date()
    return { year: now.getFullYear(), monthIndex: now.getMonth() }
  }
  return { year, monthIndex }
}

export function formatMonth(month: string): string {
  const { year, monthIndex } = parseMonth(month)
  return `${MONTH_NAMES[monthIndex]} ${year}`
}

export function formatMonthShort(month: string): string {
  const { year, monthIndex } = parseMonth(month)
  return `${MONTH_SHORT[monthIndex]} ${String(year).slice(2)}`
}

export function addMonths(month: string, delta: number): string {
  const { year, monthIndex } = parseMonth(month)
  const date = new Date(year, monthIndex + delta, 1)
  return `${date.getFullYear()}-${pad2(date.getMonth() + 1)}`
}

export function monthRange(month: string): { from: string; to: string } {
  const { year, monthIndex } = parseMonth(month)
  const lastDay = new Date(year, monthIndex + 1, 0).getDate()
  return {
    from: `${year}-${pad2(monthIndex + 1)}-01`,
    to: `${year}-${pad2(monthIndex + 1)}-${pad2(lastDay)}`,
  }
}

export function parseIsoDate(iso: string): Date {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, (month || 1) - 1, day || 1)
}

export function dateShort(iso: string): string {
  const date = parseIsoDate(iso)
  return `${date.getDate()} ${MONTH_SHORT[date.getMonth()]}`
}

export function dateLong(iso: string): string {
  const date = parseIsoDate(iso)
  return `${date.getDate()} de ${MONTH_NAMES[date.getMonth()]} de ${date.getFullYear()}`
}
