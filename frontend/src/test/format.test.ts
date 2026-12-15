import { describe, expect, it } from 'vitest'
import {
  addMonths,
  dateShort,
  formatMoney,
  formatMonth,
  monthKey,
  monthRange,
  parseMonth,
} from '../lib/format'

describe('format helpers', () => {
  it('formats amounts in US$ like the calendar', () => {
    expect(formatMoney(1234.5)).toBe('1234,50 US$')
    expect(formatMoney(12345.67)).toBe('12.345,67 US$')
    expect(formatMoney(-50)).toBe('-50,00 US$')
    expect(formatMoney(12, { signed: true })).toBe('+12,00 US$')
    expect(formatMoney(-12, { signed: true })).toBe('-12,00 US$')
    expect(formatMoney(0, { signed: true })).toBe('0,00 US$')
  })

  it('handles months and ranges', () => {
    expect(monthKey(new Date(2026, 11, 15))).toBe('2026-12')
    expect(addMonths('2026-12', 1)).toBe('2027-01')
    expect(addMonths('2026-01', -1)).toBe('2025-12')
    expect(parseMonth('2026-02')).toEqual({ year: 2026, monthIndex: 1 })
    expect(formatMonth('2026-12')).toBe('diciembre 2026')
    expect(monthRange('2026-02')).toEqual({ from: '2026-02-01', to: '2026-02-28' })
    expect(monthRange('2028-02')).toEqual({ from: '2028-02-01', to: '2028-02-29' })
    expect(dateShort('2026-12-15')).toBe('15 dic')
  })
})
