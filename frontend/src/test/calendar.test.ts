import { describe, expect, it } from 'vitest'
import {
  buildEvents,
  debtMonthlyTotal,
  fixedMonthlyTotal,
  monthlyCommitment,
  sumEventAmounts,
} from '../lib/calendar'

const cards = [{ name: 'BAC', cutoffDay: 3, dueDay: 25 }]

describe('calendar data and rules', () => {
  it('computes the monthly commitment from data, not a stale literal', () => {
    expect(fixedMonthlyTotal()).toBe(575)
    expect(debtMonthlyTotal()).toBe(647.87)
    expect(monthlyCommitment()).toBe(1222.87)
  })

  it('splits fixed items and repeats weekly items', () => {
    const events = buildEvents(2026, 11, cards)
    const gasolina = events.filter((event) => event.n === 'Gasolina')
    expect(gasolina.map((event) => event.d)).toEqual([9, 20, 25])
    expect(gasolina.every((event) => Math.abs((event.a ?? 0) - 100 / 3) < 0.0001)).toBe(true)

    const comida = events.filter((event) => event.n === 'Comida')
    expect(comida.length).toBeGreaterThan(0)
    expect(comida.every((event) => event.s.includes('martes') || event.s.includes('jueves'))).toBe(true)
    expect(comida.reduce((total, event) => total + (event.a ?? 0), 0)).toBeCloseTo(50, 6)

    const aporte = events.filter((event) => event.n === 'Aporte Madre')
    expect(aporte.map((event) => [event.d, event.a])).toEqual([
      [15, 100],
      [30, 100],
    ])

    expect(sumEventAmounts(events.filter((event) => event.t === 'f'))).toBe(575)
    expect(sumEventAmounts(events.filter((event) => event.t === 'd'))).toBe(647.87)
  })

  it('clamps day 30 and 31 to the last day of February', () => {
    const february = buildEvents(2026, 1, cards)
    const aporte = february.filter((event) => event.n === 'Aporte Madre')
    expect(aporte.map((event) => event.d)).toEqual([15, 28])
    expect(february.find((event) => event.n === 'Ahorro Empresarial')?.d).toBe(28)
    expect(february.find((event) => event.n === 'Banco Agrícola')?.d).toBe(28)
    expect(february.find((event) => event.t === 'c')?.d).toBe(3)
    expect(february.find((event) => event.t === 'p')?.d).toBe(25)
  })

  it('uses card cutoff and due days from the provided accounts', () => {
    const events = buildEvents(2026, 11, [
      { name: 'BAC', cutoffDay: 3, dueDay: 25 },
      { name: 'Sin fechas', cutoffDay: null, dueDay: null },
    ])
    expect(events.find((event) => event.n === 'Corte BAC')).toMatchObject({ t: 'c', d: 3, a: null })
    expect(events.find((event) => event.n === 'Pago BAC')).toMatchObject({ t: 'p', d: 25, a: null })
    expect(events.some((event) => event.n.includes('Sin fechas'))).toBe(false)
  })
})
